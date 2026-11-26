using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using HologramaGravitacional.Desempenho;

namespace HologramaGravitacional.WPF.Views
{
    // Painel que mede a simulação com e sem paralelismo e mostra
    // o relatório de efetividade (tempos, speedup e eficiência).
    public partial class DesempenhoView : UserControl
    {
        // Solicitação para esconder o painel.
        public event EventHandler? FecharSolicitado;

        private CancellationTokenSource? cancelamento;
        private RelatorioDesempenho? ultimoRelatorio;
        private bool medindo;

        public DesempenhoView()
        {
            InitializeComponent();

            CaixaCorpos.Text = ConfiguracaoBenchmark.QuantidadesPadraoTexto;
        }


        public void Abrir()
        {
            Visibility = Visibility.Visible;
        }


        private async void Executar_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (medindo)
            {
                return;
            }

            ConfiguracaoBenchmark configuracao;

            try
            {
                configuracao = LerConfiguracao();
            }
            catch (ArgumentException erro)
            {
                TextoStatus.Text = erro.Message;

                return;
            }

            medindo = true;

            cancelamento = new CancellationTokenSource();

            CancellationToken token = cancelamento.Token;

            TextoStatus.Text = string.Empty;
            BarraProgresso.Value = 0;
            TextoProgresso.Text = "Medindo...";

            AtualizarBotoes();

            Progress<ProgressoBenchmark> progresso =
                new Progress<ProgressoBenchmark>(p =>
                {
                    BarraProgresso.Value = p.Fracao;

                    TextoProgresso.Text =
                        $"Medindo ({p.Etapa}/{p.TotalEtapas}): {p.Descricao}";
                });

            try
            {
                // A medição ocupa os núcleos do processador por alguns
                // segundos; roda fora da thread da interface.
                RelatorioDesempenho relatorio =
                    await Task.Run(
                        () => BenchmarkParalelismo.Executar(
                            configuracao,
                            progresso,
                            token
                        ),
                        token
                    );

                ultimoRelatorio = relatorio;

                GradeCenarios.ItemsSource = relatorio.Cenarios;

                CaixaResumo.Text = relatorio.ResumoTexto();

                BarraProgresso.Value = 1;

                TextoProgresso.Text =
                    "Medição concluída em " +
                    relatorio.DuracaoSegundos.ToString("0.0") +
                    " s.";
            }
            catch (OperationCanceledException)
            {
                TextoProgresso.Text = "Medição cancelada.";
            }
            catch (Exception erro)
            {
                TextoProgresso.Text = "A medição falhou.";

                TextoStatus.Text = erro.Message;
            }
            finally
            {
                medindo = false;

                cancelamento?.Dispose();
                cancelamento = null;

                AtualizarBotoes();
            }
        }


        private ConfiguracaoBenchmark LerConfiguracao()
        {
            IReadOnlyList<int> quantidades =
                ConfiguracaoBenchmark.LerQuantidades(CaixaCorpos.Text);

            if (!int.TryParse(CaixaIteracoes.Text.Trim(), out int iteracoes))
            {
                throw new ArgumentException(
                    "Iterações por teste: informe um número inteiro."
                );
            }

            if (!int.TryParse(CaixaRepeticoes.Text.Trim(), out int repeticoes))
            {
                throw new ArgumentException(
                    "Repetições: informe um número inteiro."
                );
            }

            ConfiguracaoBenchmark configuracao =
                new ConfiguracaoBenchmark(
                    quantidades,
                    iteracoes,
                    repeticoes
                );

            configuracao.Validar();

            return configuracao;
        }


        private void Cancelar_Click(
            object sender,
            RoutedEventArgs e)
        {
            cancelamento?.Cancel();
        }


        private void Exportar_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (ultimoRelatorio == null)
            {
                return;
            }

            Microsoft.Win32.SaveFileDialog dialogo =
                new Microsoft.Win32.SaveFileDialog
                {
                    Title = "Exportar relatório de desempenho",
                    FileName =
                        $"relatorio_desempenho_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExt = ".txt",
                    Filter =
                        "Relatório em texto (*.txt)|*.txt|" +
                        "Planilha CSV (*.csv)|*.csv"
                };

            if (dialogo.ShowDialog() != true)
            {
                return;
            }

            bool csv = string.Equals(
                Path.GetExtension(dialogo.FileName),
                ".csv",
                StringComparison.OrdinalIgnoreCase
            );

            string conteudo =
                csv
                    ? ultimoRelatorio.ParaCsv()
                    : ultimoRelatorio.ParaTexto();

            try
            {
                // UTF-8 com BOM: o Excel e o Bloco de Notas
                // reconhecem os acentos corretamente.
                File.WriteAllText(
                    dialogo.FileName,
                    conteudo,
                    new UTF8Encoding(true)
                );

                TextoStatus.Text =
                    $"Relatório salvo em {dialogo.FileName}";
            }
            catch (Exception erro)
            {
                TextoStatus.Text =
                    "Não foi possível salvar o arquivo: " + erro.Message;
            }
        }


        private void Fechar_Click(
            object sender,
            RoutedEventArgs e)
        {
            // Fechar durante a medição cancela a medição.
            cancelamento?.Cancel();

            FecharSolicitado?.Invoke(
                this,
                EventArgs.Empty
            );
        }


        private void AtualizarBotoes()
        {
            BotaoExecutar.IsEnabled = !medindo;
            BotaoCancelar.IsEnabled = medindo;
            BotaoExportar.IsEnabled = !medindo && ultimoRelatorio != null;

            CaixaCorpos.IsEnabled = !medindo;
            CaixaIteracoes.IsEnabled = !medindo;
            CaixaRepeticoes.IsEnabled = !medindo;
        }
    }
}
