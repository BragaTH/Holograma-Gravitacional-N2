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
    }
}
