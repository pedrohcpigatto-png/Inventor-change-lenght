using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Inventor;
using File = System.IO.File;
using Path = System.IO.Path;

namespace RoscaAddin
{
    /// <summary>Uma peça (arquivo .ipt) cujo comprimento pode ser alterado.</summary>
    internal class Alvo
    {
        public PartDocument Doc;
        public string NomeParametro;
        public double ValorMm = double.NaN;
        public bool Bloqueado;
        public string Motivo;
        public List<ComponentOccurrence> Ocorrencias = new List<ComponentOccurrence>();

        public string NomeArquivo
        {
            get
            {
                string f = Doc.FullFileName;
                return string.IsNullOrEmpty(f) ? Doc.DisplayName : Path.GetFileName(f);
            }
        }

        public override string ToString()
        {
            string valor = double.IsNaN(ValorMm) ? "—" : ValorMm.ToString("0.##", CultureInfo.CurrentCulture) + " mm";
            string s = NomeArquivo + "   |   " + (NomeParametro ?? "?") + " = " + valor;
            if (Ocorrencias.Count > 0) s += "   (" + Ocorrencias.Count + " ocorr.)";
            if (Bloqueado) s += "   [" + Motivo + "]";
            return s;
        }
    }

    internal class ComandoComprimento
    {
        // Nomes de parâmetro procurados primeiro (sem diferenciar maiúsculas).
        private static readonly string[] NomesPreferidos =
            { "Comprimento", "Comprimento_Rosca", "Comp", "L", "Length", "Len", "G_L" };

        private const double Tolerancia = 0.01; // mm

        private readonly Inventor.Application _app;
        private PartDocument _peca;
        private AssemblyDocument _asm;
        private List<ComponentOccurrence> _selecao = new List<ComponentOccurrence>();

        public ComandoComprimento(Inventor.Application app) { _app = app; }

        private bool ModoSelecao => _asm != null && _selecao.Count > 0;

        public void Executar()
        {
            Document ativo = _app.ActiveDocument;
            if (ativo == null)
            {
                Aviso("Abra uma peça (.ipt) ou uma montagem (.iam).");
                return;
            }

            Document emEdicao = _app.ActiveEditDocument ?? ativo;

            if (emEdicao is PartDocument pd)
            {
                _peca = pd; // peça aberta sozinha ou editada dentro da montagem
            }
            else if (ativo is AssemblyDocument asm)
            {
                _asm = asm;
                _selecao = OcorrenciasSelecionadas(asm);
            }
            else
            {
                Aviso("Este comando funciona em peças (.ipt) e montagens (.iam).");
                return;
            }

            string modo;
            if (_peca != null) modo = "Peça ativa: " + _peca.DisplayName;
            else if (ModoSelecao) modo = "Montagem: " + _selecao.Count + " ocorrência(s) selecionada(s)";
            else modo = "Montagem inteira (nada selecionado): procurando todas as barras";

            bool filtrarPorPadrao = _asm != null && !ModoSelecao;

            using (var form = new FormComprimento(Coletar, modo, filtrarPorPadrao, ModoSelecao))
            {
                if (form.ShowDialog(new JanelaInventor(_app.MainFrameHWND)) != DialogResult.OK)
                    return;

                Aplicar(form.Selecionados, form.NovoComprimento, form.CriarCopia);
            }
        }

        // ------------------------------------------------------------------
        // Coleta
        // ------------------------------------------------------------------

        private List<Alvo> Coletar(double? filtroMm, bool apenasFiltro)
        {
            var lista = new List<Alvo>();

            if (_peca != null)
            {
                Alvo a = CriarAlvo(_peca, filtroMm, true);
                if (a != null) lista.Add(a);
            }
            else if (ModoSelecao)
            {
                var porArquivo = new Dictionary<string, Alvo>(StringComparer.OrdinalIgnoreCase);
                foreach (ComponentOccurrence oc in _selecao)
                {
                    PartDocument d = (PartDocument)((PartComponentDefinition)oc.Definition).Document;
                    string chave = string.IsNullOrEmpty(d.FullFileName) ? d.DisplayName : d.FullFileName;
                    if (!porArquivo.TryGetValue(chave, out Alvo a))
                    {
                        a = CriarAlvo(d, filtroMm, true);
                        if (a == null) continue;
                        porArquivo[chave] = a;
                        lista.Add(a);
                    }
                    a.Ocorrencias.Add(oc);
                }
            }
            else
            {
                foreach (Document d in _asm.AllReferencedDocuments)
                {
                    if (d.DocumentType != DocumentTypeEnum.kPartDocumentObject) continue;
                    Alvo a = CriarAlvo((PartDocument)d, filtroMm, false);
                    if (a != null) lista.Add(a);
                }
            }

            if (apenasFiltro && filtroMm.HasValue)
                lista = lista.Where(a => !double.IsNaN(a.ValorMm) && Math.Abs(a.ValorMm - filtroMm.Value) < Tolerancia).ToList();

            return lista.OrderBy(a => a.NomeArquivo).ToList();
        }

        /// <param name="mostrarSemParametro">Se true, devolve a peça mesmo sem parâmetro encontrado (marcada como bloqueada).</param>
        private Alvo CriarAlvo(PartDocument d, double? filtroMm, bool mostrarSemParametro)
        {
            var a = new Alvo { Doc = d };
            var def = d.ComponentDefinition;

            Parameter p = AcharParametro(d, filtroMm);
            if (p != null)
            {
                a.NomeParametro = p.Name;
                a.ValorMm = ValorMm(d, p) ?? double.NaN;
            }
            else if (!mostrarSemParametro)
            {
                return null;
            }
            else
            {
                a.Bloqueado = true;
                a.Motivo = "nenhum parâmetro de comprimento encontrado";
            }

            if (def.IsContentMember)
            {
                a.Bloqueado = true;
                a.Motivo = "Content Center: use 'Trocar tamanho' ou insira como Personalizado";
            }
            else if (def.IsiPartMember)
            {
                a.Bloqueado = true;
                a.Motivo = "membro de iPart: altere na tabela da fábrica";
            }
            else if (!d.IsModifiable)
            {
                a.Bloqueado = true;
                a.Motivo = "arquivo somente leitura ou bloqueado";
            }

            return a;
        }

        private static Parameter AcharParametro(PartDocument d, double? alvoMm)
        {
            Parameters pars = d.ComponentDefinition.Parameters;

            // 1) Pelo nome (Comprimento, L, Length...)
            foreach (string nome in NomesPreferidos)
                foreach (Parameter p in pars)
                    if (string.Equals(p.Name, nome, StringComparison.OrdinalIgnoreCase)
                        && Editavel(p) && ValorMm(d, p).HasValue)
                        return p;

            // 2) Pelo valor (ex.: qualquer cota de comprimento igual a 400 mm)
            if (alvoMm.HasValue)
                foreach (Parameter p in pars)
                {
                    double? v = ValorMm(d, p);
                    if (v.HasValue && Editavel(p) && Math.Abs(v.Value - alvoMm.Value) < Tolerancia)
                        return p;
                }

            return null;
        }

        private static bool Editavel(Parameter p)
        {
            try
            {
                return p.ParameterType != ParameterTypeEnum.kReferenceParameterType
                    && p.ParameterType != ParameterTypeEnum.kDerivedParameterType;
            }
            catch { return false; }
        }

        /// <summary>Valor do parâmetro em mm, ou null se não for um comprimento.</summary>
        private static double? ValorMm(PartDocument d, Parameter p)
        {
            try
            {
                string unid = Convert.ToString(p.Units);
                if (!string.IsNullOrEmpty(unid) && !d.UnitsOfMeasure.CompatibleUnits(unid, "mm"))
                    return null;
            }
            catch { /* se não der para checar a unidade, segue pelo valor */ }

            try { return Convert.ToDouble(p.Value) * 10.0; } // unidade interna = cm
            catch { return null; }
        }

        private static List<ComponentOccurrence> OcorrenciasSelecionadas(AssemblyDocument asm)
        {
            var lista = new List<ComponentOccurrence>();
            foreach (object o in asm.SelectSet)
            {
                ComponentOccurrence oc = null;
                if (o is ComponentOccurrence c) oc = c;
                else if (o is FaceProxy f) oc = f.ContainingOccurrence;
                else if (o is EdgeProxy e) oc = e.ContainingOccurrence;
                if (oc != null) AdicionarFolhas(oc, lista);
            }
            return lista;
        }

        private static void AdicionarFolhas(ComponentOccurrence oc, List<ComponentOccurrence> lista)
        {
            if (oc.DefinitionDocumentType == DocumentTypeEnum.kPartDocumentObject)
            {
                if (!lista.Contains(oc)) lista.Add(oc);
            }
            else if (oc.DefinitionDocumentType == DocumentTypeEnum.kAssemblyDocumentObject)
            {
                foreach (ComponentOccurrence sub in oc.SubOccurrences)
                    AdicionarFolhas(sub, lista);
            }
        }

        // ------------------------------------------------------------------
        // Aplicação
        // ------------------------------------------------------------------

        private void Aplicar(List<Alvo> alvos, double novoMm, bool criarCopia)
        {
            var erros = new List<string>();
            int alterados = 0;
            Document raiz = (Document)_asm ?? _peca;

            Transaction t = null;
            if (!criarCopia)
                t = _app.TransactionManager.StartTransaction((_Document)raiz, "Mudar comprimento da rosca");

            try
            {
                foreach (Alvo a in alvos)
                {
                    if (a.Bloqueado)
                    {
                        erros.Add(a.NomeArquivo + ": " + a.Motivo);
                        continue;
                    }
                    try
                    {
                        if (criarCopia && a.Ocorrencias.Count > 0)
                            CopiarESubstituir(a, novoMm);
                        else
                            AlterarNoArquivo(a.Doc, a.NomeParametro, a.ValorMm, novoMm, null);
                        alterados++;
                    }
                    catch (Exception ex)
                    {
                        erros.Add(a.NomeArquivo + ": " + ex.Message);
                    }
                }

                raiz.Update();
                t?.End();
            }
            catch
            {
                t?.Abort();
                throw;
            }

            string msg = alterados + " peça(s) alterada(s) para " +
                         novoMm.ToString("0.##", CultureInfo.CurrentCulture) + " mm.";
            if (erros.Count > 0)
                msg += "\n\nNão alteradas:\n• " + string.Join("\n• ", erros);
            MessageBox.Show(msg, "Comprimento da Rosca", MessageBoxButtons.OK,
                erros.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }

        private static void AlterarNoArquivo(PartDocument d, string nomeParam, double atualMm, double novoMm, string novoPartNumber)
        {
            Parameter p = d.ComponentDefinition.Parameters[nomeParam];
            p.Value = novoMm / 10.0; // mm -> cm (unidade interna)
            AtualizarIProperties(d, atualMm, novoMm, novoPartNumber);
            d.Update();
        }

        /// <summary>
        /// Cria uma cópia da peça com o novo comprimento (ex.: Barra_M12x400 -> Barra_M12x350)
        /// e troca só as ocorrências selecionadas. Se a cópia já existir, ela é reaproveitada.
        /// </summary>
        private void CopiarESubstituir(Alvo a, double novoMm)
        {
            string original = a.Doc.FullFileName;
            if (string.IsNullOrEmpty(original))
                throw new Exception("salve a peça antes de criar uma cópia.");

            string nomeAntigo = Path.GetFileNameWithoutExtension(original);
            string nomeNovo = TrocarComprimento(nomeAntigo, a.ValorMm, novoMm, true);
            string caminhoNovo = Path.Combine(Path.GetDirectoryName(original), nomeNovo + ".ipt");

            if (string.Equals(caminhoNovo, original, StringComparison.OrdinalIgnoreCase))
                throw new Exception("o novo comprimento é igual ao atual.");

            if (!File.Exists(caminhoNovo))
            {
                a.Doc.SaveAs(caminhoNovo, true); // salva uma cópia
                var nova = (PartDocument)_app.Documents.Open(caminhoNovo, false);
                AlterarNoArquivo(nova, a.NomeParametro, a.ValorMm, novoMm, nomeNovo);
                nova.Save();
                nova.Close(true);
            }

            foreach (ComponentOccurrence oc in a.Ocorrencias)
            {
                if (oc is ComponentOccurrenceProxy px)
                    px.NativeObject.Replace(caminhoNovo, false); // dentro de submontagem
                else
                    oc.Replace(caminhoNovo, false);
            }
        }

        private static void AtualizarIProperties(PartDocument d, double atualMm, double novoMm, string novoPartNumber)
        {
            try
            {
                PropertySet ps = d.PropertySets["Design Tracking Properties"];

                Property desc = ps["Description"];
                string vDesc = Convert.ToString(desc.Value);
                if (!string.IsNullOrEmpty(vDesc))
                    desc.Value = TrocarComprimento(vDesc, atualMm, novoMm, false);

                Property pn = ps["Part Number"];
                string vPn = Convert.ToString(pn.Value);
                if (novoPartNumber != null)
                {
                    // Cópia: evita que a lista de peças junte a peça nova com a antiga
                    string trocado = TrocarComprimento(vPn ?? "", atualMm, novoMm, false);
                    pn.Value = trocado != vPn ? trocado : novoPartNumber;
                }
                else if (!string.IsNullOrEmpty(vPn))
                {
                    pn.Value = TrocarComprimento(vPn, atualMm, novoMm, false);
                }
            }
            catch { /* iProperties são opcionais */ }
        }

        /// <summary>Troca o último "400" do texto pelo novo valor (ex.: "M12x400" -> "M12x350").</summary>
        private static string TrocarComprimento(string texto, double atualMm, double novoMm, bool garantirMudanca)
        {
            string novo = Fmt(novoMm);
            if (!double.IsNaN(atualMm))
            {
                string padrao = @"(?<!\d)" + Regex.Escape(Fmt(atualMm)) + @"(?!\d)";
                var rx = new Regex(padrao, RegexOptions.RightToLeft);
                if (rx.IsMatch(texto))
                    return rx.Replace(texto, novo, 1);
            }
            return garantirMudanca ? texto + "_L" + novo : texto;
        }

        private static string Fmt(double mm) => mm.ToString("0.##", CultureInfo.InvariantCulture);

        private static void Aviso(string msg) =>
            MessageBox.Show(msg, "Comprimento da Rosca", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /// <summary>Faz a janela abrir "presa" à janela do Inventor.</summary>
    internal class JanelaInventor : IWin32Window
    {
        public JanelaInventor(int hwnd) { Handle = new IntPtr(hwnd); }
        public IntPtr Handle { get; }
    }
}
