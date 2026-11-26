using System.ComponentModel;
using System.Runtime.CompilerServices;
using HologramaGravitacional.WPF.Models;
using HologramaGravitacional.WPF.Services;

namespace HologramaGravitacional.WPF.ViewModels
{
    public class ConfiguracaoViewModel : INotifyPropertyChanged
    {
        private const double TAMANHO_AREA_UNIVERSO = 10_000;

        private readonly PersistenciaConfiguracao persistenciaConfiguracao;

        private int quantidadeCorpos;
        private int quantidadeIteracoes;
        private double tempoFisicoPorIteracao;
        private double intervaloVisual;

        private bool gerarCorposAleatoriamente;
        private bool carregarConfiguracao;
        private bool iniciarComVelocidadeZero;
        private bool carregarUltimaSimulacao;


        public int QuantidadeCorpos
        {
            get => quantidadeCorpos;

            set
            {
                quantidadeCorpos = value;
                OnPropertyChanged();
            }
        }


        public int QuantidadeIteracoes
        {
            get => quantidadeIteracoes;

            set
            {
                quantidadeIteracoes = value;
                OnPropertyChanged();
            }
        }


        public double TempoFisicoPorIteracao
        {
            get => tempoFisicoPorIteracao;

            set
            {
                tempoFisicoPorIteracao = value;
                OnPropertyChanged();
            }
        }


        public double IntervaloVisual
        {
            get => intervaloVisual;

            set
            {
                intervaloVisual = value;
                OnPropertyChanged();
            }
        }


        public bool GerarCorposAleatoriamente
        {
            get => gerarCorposAleatoriamente;

            set
            {
                gerarCorposAleatoriamente = value;
                OnPropertyChanged();
            }
        }


        public bool IniciarComVelocidadeZero
        {
            get => iniciarComVelocidadeZero;

            set
            {
                iniciarComVelocidadeZero = value;
                OnPropertyChanged();
            }
        }


        public bool CarregarConfiguracao
        {
            get => carregarConfiguracao;

            set
            {
                carregarConfiguracao = value;
                OnPropertyChanged();
            }
        }


        public bool CarregarUltimaSimulacao
        {
            get => carregarUltimaSimulacao;

            set
            {
                carregarUltimaSimulacao = value;
                OnPropertyChanged();
            }
        }


        public ConfiguracaoViewModel()
        {
            persistenciaConfiguracao =
                new PersistenciaConfiguracao();

            DefinirValoresPadrao();

            CarregarUltimaConfiguracao();
        }


        private void DefinirValoresPadrao()
        {
            QuantidadeCorpos = 10;

            QuantidadeIteracoes = 1000;

            TempoFisicoPorIteracao = 1.0;

            IntervaloVisual = 0.05;

            GerarCorposAleatoriamente = true;

            IniciarComVelocidadeZero = false;

            CarregarConfiguracao = true;

            CarregarUltimaSimulacao = false;
        }


        public void CarregarUltimaConfiguracao()
        {
            ConfiguracaoSimulacao? configuracao =
                persistenciaConfiguracao.Carregar();

            if (configuracao == null)
            {
                return;
            }

            QuantidadeCorpos =
                configuracao.QuantidadeCorpos;

            QuantidadeIteracoes =
                configuracao.QuantidadeIteracoes;

            TempoFisicoPorIteracao =
                configuracao.TempoFisicoPorIteracao;

            IntervaloVisual =
                configuracao.IntervaloVisual;

            GerarCorposAleatoriamente =
                configuracao.GerarCorposAleatoriamente;

            IniciarComVelocidadeZero =
                configuracao.IniciarComVelocidadeZero;
        }


        public void SalvarConfiguracao()
        {
            ConfiguracaoSimulacao configuracao =
                CriarConfiguracao();

            persistenciaConfiguracao.Salvar(
                configuracao
            );
        }


        public HologramaGravitacional.Universo CriarUniverso()
        {
            HologramaGravitacional.Universo universo =
                new HologramaGravitacional.Universo();

            universo.QuantidadeIteracoes =
                QuantidadeIteracoes;

            universo.TempoEntreIteracoes =
                TempoFisicoPorIteracao;


            if (GerarCorposAleatoriamente)
            {
                HologramaGravitacional.GeradorCorpos gerador =
                    new HologramaGravitacional.GeradorCorpos();

                var corpos =
                    gerador.Gerar(
                        QuantidadeCorpos,
                        TAMANHO_AREA_UNIVERSO,
                        IniciarComVelocidadeZero
                    );

                foreach (var corpo in corpos)
                {
                    universo.AdicionarCorpo(corpo);
                }
            }

            return universo;
        }


        public ConfiguracaoSimulacao CriarConfiguracao()
        {
            return new ConfiguracaoSimulacao
            {
                QuantidadeCorpos =
                    QuantidadeCorpos,

                QuantidadeIteracoes =
                    QuantidadeIteracoes,

                TempoFisicoPorIteracao =
                    TempoFisicoPorIteracao,

                IntervaloVisual =
                    IntervaloVisual,

                GerarCorposAleatoriamente =
                    GerarCorposAleatoriamente,

                IniciarComVelocidadeZero =
                    IniciarComVelocidadeZero,

                CarregarConfiguracao =
                    CarregarConfiguracao
            };
        }


        public event PropertyChangedEventHandler? PropertyChanged;


        protected void OnPropertyChanged(
            [CallerMemberName]
            string? nomePropriedade = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(
                    nomePropriedade
                )
            );
        }
    }
}