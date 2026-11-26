using System;
using System.Windows;
using System.Windows.Controls;
using HologramaGravitacional.Persistencia;
using HologramaGravitacional.WPF.Models;
using HologramaGravitacional.WPF.ViewModels;

namespace HologramaGravitacional.WPF.Views
{
    public partial class ConfiguracaoView : UserControl
    {
        public event EventHandler<
            (
                HologramaGravitacional.Universo Universo,
                ConfiguracaoSimulacao Configuracao
            )>?
            IniciarSimulacaoSolicitado;

        private readonly ConfiguracaoViewModel viewModel;

        // NOVO (N2 - BD II): acesso ao banco para a consulta de histórico
        // a partir da tela inicial.
        private readonly RepositorioSessoes repositorio =
            new RepositorioSessoes();

        public ConfiguracaoView()
        {
            InitializeComponent();

            // NOVO (N2 - BD II): o botão FECHAR de cada painel apenas o
            // esconde, voltando para a tela inicial.
            PainelHistorico.FecharSolicitado +=
                (_, _) => PainelHistorico.Visibility = Visibility.Collapsed;


            // NOVO (N2 - BD II): quando o usuário pede para repetir uma
            // sessão no histórico, monta o universo a partir do banco e
            // inicia a simulação.
            PainelHistorico.RepetirSessaoSolicitado +=
                PainelHistorico_RepetirSessaoSolicitado;

            PainelDesempenho.FecharSolicitado +=
                (_, _) => PainelDesempenho.Visibility = Visibility.Collapsed;

            viewModel =
                new ConfiguracaoViewModel();

            DataContext = viewModel;
        }

        // NOVO (N2 - BD II): abre o histórico de sessões gravadas no banco.
        // Não há sessão em andamento nesta tela, então nenhuma vem
        // pré-selecionada (a mais recente é escolhida).
        private async void Historico_Click(
            object sender,
            RoutedEventArgs e)
        {
            await PainelHistorico.AbrirAsync(
                repositorio,
                null
            );
        }

        // NOVO (N2 - BD II): abre o teste de desempenho sequencial x paralelo.
        // Aqui não há simulação rodando, então a medição não é distorcida.
        private void Desempenho_Click(
            object sender,
            RoutedEventArgs e)
        {
            PainelDesempenho.Abrir();
        }

        private void IniciarSimulacao_Click(
            object sender,
            RoutedEventArgs e)
        {
            ConfiguracaoSimulacao configuracao =
                viewModel.CriarConfiguracao();

            // Salva a última configuração utilizada.
            viewModel.SalvarConfiguracao();

            HologramaGravitacional.Universo universo =
                viewModel.CriarUniverso();

            IniciarSimulacaoSolicitado?.Invoke(
                this,
                (universo, configuracao)
            );
        }

        // NOVO (N2 - BD II): repete uma simulação já gravada. Lê do banco
        // os corpos iniciais (iteração 0) da sessão escolhida e remonta o
        // universo com eles, usando o número de iterações e o tempo físico
        // DA SESSÃO ORIGINAL (não os da tela), para ser fiel à simulação
        // original. Como a física é determinística, partir do mesmo estado
        // inicial com os mesmos parâmetros reproduz a simulação.
        private async void PainelHistorico_RepetirSessaoSolicitado(
            object? sender,
            SessaoResumo sessao)
        {
            try
            {
                IReadOnlyList<HologramaGravitacional.Corpo> corpos =
                    await repositorio.CarregarCorposIniciaisAsync(sessao.Id);

                if (corpos.Count == 0)
                {
                    MessageBox.Show(
                        "Esta sessão não tem corpos gravados para repetir.",
                        "Repetir simulação",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );

                    return;
                }

                // Monta o universo com os corpos lidos do banco e os
                // parâmetros da sessão original.
                HologramaGravitacional.Universo universo =
                    new HologramaGravitacional.Universo();

                universo.QuantidadeIteracoes = sessao.IteracoesPlanejadas;
                universo.TempoEntreIteracoes = sessao.TempoFisicoPorIteracao;

                foreach (HologramaGravitacional.Corpo corpo in corpos)
                {
                    universo.AdicionarCorpo(corpo);
                }

                // Configuração para a simulação, com os parâmetros da
                // sessão original.
                ConfiguracaoSimulacao configuracao =
                    viewModel.CriarConfiguracao();

                configuracao.QuantidadeCorpos = corpos.Count;
                configuracao.QuantidadeIteracoes = sessao.IteracoesPlanejadas;
                configuracao.TempoFisicoPorIteracao = sessao.TempoFisicoPorIteracao;
                configuracao.IntervaloVisual = sessao.IntervaloVisual;

                // Esconde o histórico e inicia a simulação repetida.
                PainelHistorico.Visibility = Visibility.Collapsed;

                IniciarSimulacaoSolicitado?.Invoke(
                    this,
                    (universo, configuracao)
                );
            }
            catch (Exception erro)
            {
                MessageBox.Show(
                    "Não foi possível carregar a simulação para repetir.\n\n" +
                    "Detalhe: " + erro.Message,
                    "Repetir simulação",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
            }
        }
    }
}
