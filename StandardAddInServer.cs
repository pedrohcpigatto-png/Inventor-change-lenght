using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Inventor;

namespace RoscaAddin
{
    /// <summary>
    /// Ponto de entrada do add-in. Cria o botão "Comprimento da Rosca"
    /// na aba Ferramentas dos ambientes de Peça e Montagem.
    /// </summary>
    [ComVisible(true)]
    [Guid("8F3C2A71-5D4E-4B9A-9C61-2E7A0B4D13F5")]
    public class StandardAddInServer : ApplicationAddInServer
    {
        public const string ClientId = "{8F3C2A71-5D4E-4B9A-9C61-2E7A0B4D13F5}";
        private const string PainelId = "RoscaAddin.PainelRoscas";
        private const string BotaoId = "RoscaAddin.MudarComprimento";

        private Inventor.Application _app;
        private ButtonDefinition _botao;

        public void Activate(ApplicationAddInSite addInSiteObject, bool firstTime)
        {
            _app = addInSiteObject.Application;

            _botao = _app.CommandManager.ControlDefinitions.AddButtonDefinition(
                "Comprimento da Rosca",
                BotaoId,
                CommandTypesEnum.kShapeEditCmdType,
                ClientId,
                "Muda o comprimento de barras roscadas (ex.: 400 mm) na peça ou na montagem.",
                "Mudar comprimento da rosca",
                Type.Missing,
                Type.Missing,
                ButtonDisplayEnum.kAlwaysDisplayText);

            _botao.OnExecute += AoClicar;
            CriarRibbon();
        }

        private void CriarRibbon()
        {
            foreach (string nomeRibbon in new[] { "Part", "Assembly" })
            {
                try
                {
                    Ribbon ribbon = _app.UserInterfaceManager.Ribbons[nomeRibbon];
                    RibbonTab aba = ribbon.RibbonTabs["id_TabTools"];

                    RibbonPanel painel = null;
                    try { painel = aba.RibbonPanels[PainelId]; } catch { /* ainda não existe */ }
                    if (painel == null)
                        painel = aba.RibbonPanels.Add("Roscas", PainelId, ClientId);

                    bool jaExiste = false;
                    foreach (CommandControl c in painel.CommandControls)
                    {
                        try
                        {
                            if (c.ControlDefinition != null && c.ControlDefinition.InternalName == BotaoId)
                                jaExiste = true;
                        }
                        catch { }
                    }
                    if (!jaExiste)
                        painel.CommandControls.AddButton(_botao, true);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("RoscaAddin: falha ao criar ribbon " + nomeRibbon + ": " + ex.Message);
                }
            }
        }

        private void AoClicar(NameValueMap context)
        {
            try
            {
                new ComandoComprimento(_app).Executar();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro: " + ex.Message, "Comprimento da Rosca",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void Deactivate()
        {
            if (_botao != null)
            {
                _botao.OnExecute -= AoClicar;
                Marshal.ReleaseComObject(_botao);
                _botao = null;
            }
            _app = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        public void ExecuteCommand(int commandID) { }

        public object Automation => null;
    }
}
