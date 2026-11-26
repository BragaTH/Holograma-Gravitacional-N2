using System;
using System.ComponentModel;
using System.Windows;
using HologramaGravitacional.WPF.Views;

namespace HologramaGravitacional.WPF
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            MostrarConfiguracao();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            // Se a janela for fechada com uma sessão aberta, registra
            // o encerramento dela no banco.
            if (ConteudoPrincipal.Content is SimulacaoView simulacaoView)
            {
                simulacaoView.EncerrarAoFecharJanela();
            }

            base.OnClosing(e);
        }

        private void MostrarConfiguracao()
        {
            ConfiguracaoView configuracaoView =
                new ConfiguracaoView();

            configuracaoView.IniciarSimulacaoSolicitado +=
                ConfiguracaoView_IniciarSimulacaoSolicitado;

            ConteudoPrincipal.Content =
                configuracaoView;
        }

        private void ConfiguracaoView_IniciarSimulacaoSolicitado(
            object? sender,
            (
                HologramaGravitacional.Universo Universo,
                HologramaGravitacional.WPF.Models.ConfiguracaoSimulacao Configuracao
            ) dados)
        {
            MostrarSimulacao(
                dados.Universo,
                dados.Configuracao
            );
        }

        private void MostrarSimulacao(
            HologramaGravitacional.Universo universo,
            HologramaGravitacional.WPF.Models.ConfiguracaoSimulacao configuracao)
        {
            SimulacaoView simulacaoView =
                new SimulacaoView(
                    universo,
                    configuracao
                );

            // Quando o usuário clicar em FECHAR
            // na SimulacaoView, volta para a tela
            // de configuração.
            simulacaoView.FecharSolicitado +=
                SimulacaoView_FecharSolicitado;

            ConteudoPrincipal.Content =
                simulacaoView;
        }

        private void SimulacaoView_FecharSolicitado(
            object? sender,
            EventArgs e)
        {
            MostrarConfiguracao();
        }
    }
}