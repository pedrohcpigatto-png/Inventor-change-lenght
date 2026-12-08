using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RoscaAddin
{
    /// <summary>Janela para escolher as barras e o novo comprimento.</summary>
    internal class FormComprimento : Form
    {
        private readonly Func<double?, bool, List<Alvo>> _coletar;

        private readonly CheckedListBox _lista = new CheckedListBox();
        private readonly NumericUpDown _numFiltro = new NumericUpDown();
        private readonly NumericUpDown _numNovo = new NumericUpDown();
        private readonly CheckBox _chkFiltro = new CheckBox();
        private readonly CheckBox _chkCopia = new CheckBox();
        private readonly Label _lblInfo = new Label();

        public double NovoComprimento => (double)_numNovo.Value;
        public bool CriarCopia => _chkCopia.Enabled && _chkCopia.Checked;
        public List<Alvo> Selecionados => _lista.CheckedItems.Cast<Alvo>().ToList();

        public FormComprimento(Func<double?, bool, List<Alvo>> coletar, string modo,
                               bool filtrarPorPadrao, bool podeCriarCopia)
        {
            _coletar = coletar;

            Text = "Comprimento da Rosca";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(560, 440);
            Font = new Font("Segoe UI", 9f);

            var lblModo = new Label { Text = modo, Location = new Point(12, 12), Size = new Size(536, 20), Font = new Font(Font, FontStyle.Bold) };

            _chkFiltro.Text = "Mostrar só peças com comprimento atual de";
            _chkFiltro.Location = new Point(12, 42);
            _chkFiltro.AutoSize = true;
            _chkFiltro.Checked = filtrarPorPadrao;
            _chkFiltro.CheckedChanged += (s, e) => Recarregar();

            ConfigurarNumero(_numFiltro, new Point(290, 40), 400m);
            var lblMm1 = new Label { Text = "mm", Location = new Point(375, 44), AutoSize = true };
            var btnBuscar = new Button { Text = "Buscar", Location = new Point(420, 39), Size = new Size(80, 26) };
            btnBuscar.Click += (s, e) => Recarregar();

            _lista.Location = new Point(12, 74);
            _lista.Size = new Size(536, 210);
            _lista.CheckOnClick = true;
            _lista.HorizontalScrollbar = true;

            var btnTodas = new Button { Text = "Marcar todas", Location = new Point(12, 290), Size = new Size(110, 26) };
            btnTodas.Click += (s, e) => { for (int i = 0; i < _lista.Items.Count; i++) _lista.SetItemChecked(i, true); };
            var btnNenhuma = new Button { Text = "Desmarcar", Location = new Point(128, 290), Size = new Size(110, 26) };
            btnNenhuma.Click += (s, e) => { for (int i = 0; i < _lista.Items.Count; i++) _lista.SetItemChecked(i, false); };

            _lblInfo.Location = new Point(250, 295);
            _lblInfo.Size = new Size(298, 20);
            _lblInfo.ForeColor = SystemColors.GrayText;

            var lblNovo = new Label { Text = "Novo comprimento:", Location = new Point(12, 334), AutoSize = true, Font = new Font(Font, FontStyle.Bold) };
            ConfigurarNumero(_numNovo, new Point(140, 330), 400m);
            var lblMm2 = new Label { Text = "mm", Location = new Point(225, 334), AutoSize = true };

            _chkCopia.Text = "Criar nova peça e trocar só nas ocorrências selecionadas\n(as outras continuam com o comprimento atual)";
            _chkCopia.Location = new Point(12, 362);
            _chkCopia.Size = new Size(536, 36);
            _chkCopia.Enabled = podeCriarCopia;
            _chkCopia.Checked = podeCriarCopia;

            var ok = new Button { Text = "Aplicar", Location = new Point(372, 404), Size = new Size(85, 28) };
            ok.Click += AoConfirmar;
            var cancelar = new Button { Text = "Cancelar", Location = new Point(463, 404), Size = new Size(85, 28), DialogResult = DialogResult.Cancel };

            AcceptButton = ok;
            CancelButton = cancelar;

            Controls.AddRange(new Control[]
            {
                lblModo, _chkFiltro, _numFiltro, lblMm1, btnBuscar, _lista, btnTodas, btnNenhuma,
                _lblInfo, lblNovo, _numNovo, lblMm2, _chkCopia, ok, cancelar
            });

            Shown += (s, e) => { Recarregar(); _numNovo.Select(0, _numNovo.Text.Length); _numNovo.Focus(); };
        }

        private static void ConfigurarNumero(NumericUpDown n, Point pos, decimal valor)
        {
            n.Location = pos;
            n.Size = new Size(80, 24);
            n.DecimalPlaces = 1;
            n.Minimum = 1m;
            n.Maximum = 20000m;
            n.Increment = 10m;
            n.Value = valor;
            n.TextAlign = HorizontalAlignment.Right;
        }

        private void Recarregar()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                _lista.BeginUpdate();
                _lista.Items.Clear();
                foreach (Alvo a in _coletar((double)_numFiltro.Value, _chkFiltro.Checked))
                    _lista.Items.Add(a, !a.Bloqueado);
                _lista.EndUpdate();

                _lblInfo.Text = _lista.Items.Count == 0
                    ? "Nenhuma barra encontrada."
                    : _lista.Items.Count + " peça(s) encontrada(s).";
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void AoConfirmar(object sender, EventArgs e)
        {
            if (_lista.CheckedItems.Count == 0)
            {
                MessageBox.Show("Marque pelo menos uma peça.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
