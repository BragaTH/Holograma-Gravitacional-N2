using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using HologramaGravitacional.Persistencia;
using HologramaGravitacional.WPF.Services;

namespace HologramaGravitacional.WPF.Views
{
    public partial class SimulacaoView : UserControl
    {
        private readonly HologramaGravitacional.Universo universo;
        private readonly ConversorCoordenadas conversor;

        private readonly HologramaGravitacional.WPF.Models.ConfiguracaoSimulacao configuracao;

        private System.Windows.Point ultimaPosicaoMouse;

        private bool movimentandoUniverso;
        private bool executando;
        // Banco MySQL onde a sessão e suas iterações são gravadas.
        private readonly RepositorioSessoes repositorio;

        // ALTERADO (N2 - BD II): CapturaUniverso deixou de ser estática.
        // Ela lembra quais corpos já foram gravados na sessão (para gravar
        // nome, massa e densidade só uma vez), então há uma instância por
        // sessão, isto é, por SimulacaoView.
        private readonly CapturaUniverso captura = new CapturaUniverso();

        // Identificador da sessão no banco (criada no primeiro INICIAR).
        private long? sessaoId;

        // Indica que uma gravação falhou; as demais são ignoradas
        // para não repetir o aviso a cada iteração.
        private bool gravacaoFalhou;

        private bool sessaoEncerrada;

        // Execução em andamento, para o FECHAR aguardar o fim da
        // iteração que estiver sendo gravada.
        private Task? execucaoAtual;
        private int iteracaoAtual;
        private int quantidadeFusoesAnterior;

        private System.Windows.Point? posicaoFusao;
        private double intensidadeFusao;

        private CancellationTokenSource? cancelamento;

        // O universo físico possui coordenadas entre
        // -10.000 m e +10.000 m.
        private const double TAMANHO_AREA_UNIVERSO = 10_000;

        // Evento solicitado pela janela principal quando
        // o usuário deseja fechar a simulação.
        public event EventHandler? FecharSolicitado;


        public SimulacaoView(
            HologramaGravitacional.Universo universo,
            HologramaGravitacional.WPF.Models.ConfiguracaoSimulacao configuracao)
        {
            InitializeComponent();

            this.universo = universo;
            this.configuracao = configuracao;
            repositorio = new RepositorioSessoes();

            // O botão FECHAR do painel de histórico apenas o esconde.
            PainelHistorico.FecharSolicitado +=
                (_, _) => PainelHistorico.Visibility = Visibility.Collapsed;

            // O mesmo vale para o painel de desempenho.
            PainelDesempenho.FecharSolicitado +=
                (_, _) => PainelDesempenho.Visibility = Visibility.Collapsed;

            quantidadeFusoesAnterior =
                universo.QuantidadeFusoes;

            conversor =
                new ConversorCoordenadas(
                    TAMANHO_AREA_UNIVERSO
                );

            Loaded += SimulacaoView_Loaded;
            SizeChanged += SimulacaoView_SizeChanged;

            CanvasUniverso.MouseWheel +=
                CanvasUniverso_MouseWheel;

            CanvasUniverso.MouseLeftButtonDown +=
                CanvasUniverso_MouseLeftButtonDown;

            CanvasUniverso.MouseLeftButtonUp +=
                CanvasUniverso_MouseLeftButtonUp;

            CanvasUniverso.MouseMove +=
                CanvasUniverso_MouseMove;

            CanvasUniverso.MouseRightButtonDown +=
                CanvasUniverso_MouseRightButtonDown;

            // Estado inicial dos botões.
            AtualizarEstadoBotoes();
        }


        private void SimulacaoView_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            DesenharCorpos();

            AtualizarEstadoBotoes();
        }


        private void SimulacaoView_SizeChanged(
            object sender,
            SizeChangedEventArgs e)
        {
            if (CanvasUniverso.ActualWidth > 0 &&
                CanvasUniverso.ActualHeight > 0)
            {
                DesenharCorpos();
            }
        }


        // =========================================================
        // CONTROLE DA SIMULAÇÃO
        // =========================================================

        private async Task ExecutarSimulacaoAsync(
            CancellationToken token)
        {
            executando = true;

            AtualizarEstadoBotoes();

            // No primeiro INICIAR abre a sessão no banco e grava
            // o estado inicial do Universo (iteração 0).
            await GarantirSessaoAsync();

            while (
                executando &&
                iteracaoAtual < universo.QuantidadeIteracoes)
            {
                token.ThrowIfCancellationRequested();

                // Executa uma iteração completa da física.
                universo.ExecutarIteracao(
                    universo.TempoEntreIteracoes
                );

                iteracaoAtual++;

                // Atualiza a representação visual.
                DesenharCorpos();

                // Grava o estado desta iteração no banco.
                await RegistrarIteracaoAsync();

                // Aguarda o intervalo visual.
                await Task.Delay(
                    TimeSpan.FromSeconds(
                        configuracao.IntervaloVisual
                    ),
                    token
                );
            }

            executando = false;

            if (iteracaoAtual >= universo.QuantidadeIteracoes)
            {
                await FinalizarSessaoAsync(StatusSessao.Finalizada);
            }
        }


        private async void Iniciar_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (executando)
            {
                return;
            }

            // Se a simulação já terminou, não reinicia
            // automaticamente um novo universo.
            if (iteracaoAtual >=
                universo.QuantidadeIteracoes)
            {
                TextoStatus.Text =
                    "Status: Finalizada";

                AtualizarEstadoBotoes();

                return;
            }

            cancelamento?.Dispose();

            cancelamento =
                new CancellationTokenSource();

            TextoStatus.Text =
                "Status: Executando";

            AtualizarEstadoBotoes();

            try
            {
                execucaoAtual = ExecutarSimulacaoAsync(
                    cancelamento.Token
                );

                await execucaoAtual;

                if (iteracaoAtual >=
                    universo.QuantidadeIteracoes)
                {
                    TextoStatus.Text =
                        "Status: Finalizada";
                }
                else
                {
                    TextoStatus.Text =
                        "Status: Pausada";
                }
            }
            catch (OperationCanceledException)
            {
                // Cancelamento provocado pelo botão PAUSAR.
                if (iteracaoAtual <
                    universo.QuantidadeIteracoes)
                {
                    TextoStatus.Text =
                        "Status: Pausada";
                }
            }
            finally
            {
                cancelamento?.Dispose();
                cancelamento = null;
                execucaoAtual = null;

                AtualizarEstadoBotoes();
            }
        }


        private void Pausar_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!executando)
            {
                return;
            }

            // Primeiro informa ao loop que deve parar.
            executando = false;

            // Cancela o Delay atual para que a pausa
            // aconteça imediatamente.
            cancelamento?.Cancel();

            TextoStatus.Text =
                "Status: Pausada";

            DesenharCorpos();

            AtualizarEstadoBotoes();
        }


private async void Fechar_Click(
    object sender,
    RoutedEventArgs e)
        {
            // Para a execução.
            executando = false;

            cancelamento?.Cancel();

            // Aguarda a iteração em andamento terminar de ser gravada
            // antes de encerrar a sessão no banco.
            Task? tarefa = execucaoAtual;

            if (tarefa != null)
            {
                try
                {
                    await tarefa;
                }
                catch (OperationCanceledException)
                {
                    // Esperado: o cancelamento interrompe a espera visual.
                }
            }

            // Sessão que não chegou à última iteração fica "Interrompida".
            await FinalizarSessaoAsync(
                iteracaoAtual >= universo.QuantidadeIteracoes
                    ? StatusSessao.Finalizada
                    : StatusSessao.Interrompida
            );

            TextoStatus.Text =
                "Status: Sessão encerrada";

            // Volta para a tela de configuração.
            FecharSolicitado?.Invoke(
                this,
                EventArgs.Empty
            );
        }




        // =========================================================
        // SESSÃO NO BANCO DE DADOS
        // =========================================================

        private async Task GarantirSessaoAsync()
        {
            if (sessaoId != null || gravacaoFalhou)
            {
                return;
            }

            try
            {
                long novaSessaoId =
                    await repositorio.CriarSessaoAsync(
                        new NovaSessao(
                            universo.QuantidadeCorpos,
                            universo.QuantidadeIteracoes,
                            universo.TempoEntreIteracoes,
                            configuracao.IntervaloVisual,
                            configuracao.GerarCorposAleatoriamente,
                            configuracao.IniciarComVelocidadeZero
                        )
                    );

                sessaoId = novaSessaoId;

                // Estado inicial do Universo, antes da primeira iteração.
                await repositorio.SalvarIteracaoAsync(
                    novaSessaoId,
                    captura.Capturar(universo, 0)
                );

                TextoBanco.Text =
                    $"Banco: gravando sessão {novaSessaoId}";
            }
            catch (Exception erro)
            {
                MostrarErroBanco(erro);
            }
        }


        private async Task RegistrarIteracaoAsync()
        {
            if (sessaoId == null || gravacaoFalhou)
            {
                return;
            }

            try
            {
                // A captura acontece na thread da interface, enquanto
                // o estado do Universo está consistente. Só a gravação
                // é assíncrona.
                IteracaoRegistro registro =
                    captura.Capturar(
                        universo,
                        iteracaoAtual
                    );

                await repositorio.SalvarIteracaoAsync(
                    sessaoId.Value,
                    registro
                );
            }
            catch (Exception erro)
            {
                MostrarErroBanco(erro);
            }
        }


        private async Task FinalizarSessaoAsync(string status)
        {
            if (sessaoId == null || sessaoEncerrada)
            {
                return;
            }

            sessaoEncerrada = true;

            try
            {
                await repositorio.FinalizarSessaoAsync(
                    sessaoId.Value,
                    status
                );

                if (!gravacaoFalhou)
                {
                    TextoBanco.Text =
                        $"Banco: sessão {sessaoId} {status.ToLowerInvariant()}";
                }
            }
            catch (Exception erro)
            {
                MostrarErroBanco(erro);
            }
        }


        // Chamado quando a janela inteira é fechada (no X), caso em que
        // o botão FECHAR não é clicado. Registra o fim da sessão no banco.
        public void EncerrarAoFecharJanela()
        {
            executando = false;

            cancelamento?.Cancel();

            if (sessaoId == null || sessaoEncerrada)
            {
                return;
            }

            sessaoEncerrada = true;

            try
            {
                string status =
                    iteracaoAtual >= universo.QuantidadeIteracoes
                        ? StatusSessao.Finalizada
                        : StatusSessao.Interrompida;

                // O repositório não captura o contexto da interface,
                // então aguardar aqui não provoca deadlock.
                repositorio
                    .FinalizarSessaoAsync(sessaoId.Value, status)
                    .GetAwaiter()
                    .GetResult();
            }
            catch
            {
                // Uma falha ao fechar o programa não deve impedir o fechamento.
            }
        }


        private void MostrarErroBanco(Exception erro)
        {
            TextoBanco.Text =
                "Banco: indisponível, iterações não estão sendo salvas";

            if (gravacaoFalhou)
            {
                return;
            }

            gravacaoFalhou = true;

            MessageBox.Show(
                "Não foi possível gravar a sessão no MySQL.\n" +
                "A simulação continua, mas as iterações não estão " +
                "sendo salvas.\n\n" +
                $"Detalhe: {erro.Message}",
                "Banco de dados",
                MessageBoxButton.OK,
                MessageBoxImage.Warning
            );
        }


        private async void Historico_Click(
            object sender,
            RoutedEventArgs e)
        {
            await PainelHistorico.AbrirAsync(
                repositorio,
                sessaoId
            );
        }


        private void Desempenho_Click(
            object sender,
            RoutedEventArgs e)
        {
            // Uma simulação em andamento disputaria os núcleos do
            // processador com a medição e distorceria os tempos.
            if (executando)
            {
                MessageBox.Show(
                    "Pause a simulação antes de abrir o relatório de " +
                    "desempenho. Ela disputaria o processador com a " +
                    "medição e distorceria os tempos.",
                    "Desempenho",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );

                return;
            }

            PainelDesempenho.Abrir();
        }


        private void AtualizarEstadoBotoes()
        {
            if (BotaoIniciar == null ||
                BotaoPausar == null ||
                BotaoFechar == null)
            {
                return;
            }

            if (executando)
            {
                BotaoIniciar.Content =
                    "▶ CONTINUAR";

                BotaoIniciar.IsEnabled =
                    false;

                BotaoPausar.IsEnabled =
                    true;
            }
            else
            {
                if (iteracaoAtual == 0)
                {
                    BotaoIniciar.Content =
                        "▶ INICIAR";
                }
                else
                {
                    BotaoIniciar.Content =
                        "▶ CONTINUAR";
                }

                BotaoIniciar.IsEnabled =
                    iteracaoAtual <
                    universo.QuantidadeIteracoes;

                BotaoPausar.IsEnabled =
                    false;
            }

            BotaoFechar.IsEnabled = true;
        }


        // =========================================================
        // DESENHO DOS CORPOS
        // =========================================================

        private void DesenharCorpos()
        {
            CanvasUniverso.Children.Clear();

            foreach (var corpo in universo.Corpos)
            {
                DesenharCorpo(corpo);
            }

            // Procura o par de corpos que está
            // proporcionalmente mais próximo da colisão.
            var par =
                EncontrarParMaisProximoDaColisao();

            if (par.HasValue)
            {
                HologramaGravitacional.Corpo corpoA =
                    par.Value.A;

                HologramaGravitacional.Corpo corpoB =
                    par.Value.B;

                // A cruz aparece somente quando os corpos
                // entram na zona de aproximação.
                if (EstaNaZonaDeAproximacao(
                    corpoA,
                    corpoB))
                {
                    var forcaA =
                        universo.CalcularForcaResultante(
                            corpoA
                        );

                    var forcaB =
                        universo.CalcularForcaResultante(
                            corpoB
                        );

                    DesenharCruzDeForca(
                        corpoA,
                        forcaA.X,
                        forcaA.Y
                    );

                    DesenharCruzDeForca(
                        corpoB,
                        forcaB.X,
                        forcaB.Y
                    );
                }
            }

            TextoCorpos.Text =
                $"Corpos: {universo.QuantidadeCorpos}";

            TextoIteracao.Text =
                $"Iteração: {iteracaoAtual}";

            DetectarFusao();
        }


        private void DesenharCorpo(
            HologramaGravitacional.Corpo corpo)
        {
            var posicao =
                conversor.Converter(
                    corpo.PosX,
                    corpo.PosY,
                    CanvasUniverso.ActualWidth,
                    CanvasUniverso.ActualHeight
                );

            double tamanhoUniversoEmPixels =
                Math.Min(
                    CanvasUniverso.ActualWidth,
                    CanvasUniverso.ActualHeight
                );

            double escala =
                tamanhoUniversoEmPixels /
                (2 * TAMANHO_AREA_UNIVERSO);

            escala *= conversor.Zoom;


            double diametro =
                corpo.Raio * 2 * escala;

            if (!double.IsFinite(diametro) || diametro <= 0)
            {
                return;
            }

            Ellipse circulo =
                new Ellipse
                {
                    Width = diametro,
                    Height = diametro,
                    Fill = ServicoCoresCorpos.ObterCor(corpo.Massa)
                };

            Canvas.SetLeft(
                circulo,
                posicao.X - diametro / 2
            );

            Canvas.SetTop(
                circulo,
                posicao.Y - diametro / 2
            );

            CanvasUniverso.Children.Add(circulo);

           
        }


        // =========================================================
        // ZOOM E MOVIMENTAÇÃO
        // =========================================================

        private void CanvasUniverso_MouseWheel(
            object sender,
            System.Windows.Input.MouseWheelEventArgs e)
        {
            double fator;

            if (e.Delta > 0)
            {
                fator = 1.2;
            }
            else
            {
                fator = 1.0 / 1.2;
            }

            conversor.AplicarZoom(
                fator,
                CanvasUniverso.ActualWidth,
                CanvasUniverso.ActualHeight
            );

            DesenharCorpos();
        }


        private void CanvasUniverso_MouseLeftButtonDown(
            object sender,
            System.Windows.Input.MouseButtonEventArgs e)
        {
            movimentandoUniverso = true;

            ultimaPosicaoMouse =
                e.GetPosition(
                    CanvasUniverso
                );

            CanvasUniverso.CaptureMouse();
        }


        private void CanvasUniverso_MouseLeftButtonUp(
            object sender,
            System.Windows.Input.MouseButtonEventArgs e)
        {
            movimentandoUniverso = false;

            CanvasUniverso.ReleaseMouseCapture();
        }


        private void CanvasUniverso_MouseMove(
            object sender,
            System.Windows.Input.MouseEventArgs e)
        {
            if (!movimentandoUniverso)
            {
                return;
            }

            System.Windows.Point posicaoAtual =
                e.GetPosition(
                    CanvasUniverso
                );

            double deltaX =
                posicaoAtual.X -
                ultimaPosicaoMouse.X;

            double deltaY =
                posicaoAtual.Y -
                ultimaPosicaoMouse.Y;

            conversor.Mover(
                deltaX,
                deltaY
            );

            ultimaPosicaoMouse =
                posicaoAtual;

            DesenharCorpos();
        }


        private void CanvasUniverso_MouseRightButtonDown(
            object sender,
            System.Windows.Input.MouseButtonEventArgs e)
        {
            conversor.Resetar();

            DesenharCorpos();
        }


        // =========================================================
        // FUSÃO
        // =========================================================

        private void DetectarFusao()
        {
            if (universo.QuantidadeFusoes <=
                quantidadeFusoesAnterior)
            {
                return;
            }

            quantidadeFusoesAnterior =
                universo.QuantidadeFusoes;

            if (universo.Corpos.Count == 0)
            {
                return;
            }

            HologramaGravitacional.Corpo
                corpoResultante =
                    universo.Corpos[^1];

            var coordenadasFusao =
                conversor.Converter(
                    corpoResultante.PosX,
                    corpoResultante.PosY,
                    CanvasUniverso.ActualWidth,
                    CanvasUniverso.ActualHeight
                );

            posicaoFusao =
                new System.Windows.Point(
                    coordenadasFusao.X,
                    coordenadasFusao.Y
                );

            intensidadeFusao = 1.0;

            DesenharEfeitoFusao();
        }


        private void DesenharEfeitoFusao()
        {
            if (!posicaoFusao.HasValue)
            {
                return;
            }

            double tamanho =
                30 + (120 * intensidadeFusao);

            Ellipse efeito =
                new Ellipse
                {
                    Width = tamanho,
                    Height = tamanho,
                    Stroke = Brushes.White,
                    StrokeThickness = 3,
                    Opacity = intensidadeFusao
                };

            Canvas.SetLeft(
                efeito,
                posicaoFusao.Value.X -
                tamanho / 2
            );

            Canvas.SetTop(
                efeito,
                posicaoFusao.Value.Y -
                tamanho / 2
            );

            CanvasUniverso.Children.Add(
                efeito
            );
        }


        // =========================================================
        // ZONA DE APROXIMAÇÃO
        // =========================================================

        private bool EstaNaZonaDeAproximacao(
            HologramaGravitacional.Corpo corpoA,
            HologramaGravitacional.Corpo corpoB)
        {
            double distancia =
                HologramaGravitacional.CalculosFisicos
                    .CalcularDistancia(
                        corpoA,
                        corpoB
                    );

            double distanciaColisao =
                corpoA.Raio +
                corpoB.Raio;

            // A visualização da força começa
            // quando os corpos estão próximos.
            double limiteVisualizacao =
                distanciaColisao * 2.0;

            return distancia <=
                   limiteVisualizacao;
        }


        // =========================================================
        // CRUZ DE FORÇA
        // =========================================================

        private void DesenharCruzDeForca(
            HologramaGravitacional.Corpo corpo,
            double forcaX,
            double forcaY)
        {
            // Conversão visual de Newtons para pixels.
            const double escalaVisual =
                0.000001;

            var coordenadas =
                conversor.Converter(
                    corpo.PosX,
                    corpo.PosY,
                    CanvasUniverso.ActualWidth,
                    CanvasUniverso.ActualHeight
                );

            double tamanhoX =
                Math.Abs(forcaX) *
                escalaVisual;

            double tamanhoY =
                Math.Abs(forcaY) *
                escalaVisual;

            // Garante visualização mínima.
            tamanhoX =
                Math.Max(
                    tamanhoX,
                    5
                );

            tamanhoY =
                Math.Max(
                    tamanhoY,
                    5
                );

            // Limite visual.
            tamanhoX =
                Math.Min(
                    tamanhoX,
                    150
                );

            tamanhoY =
                Math.Min(
                    tamanhoY,
                    150
                );

            // Componente horizontal.
            Line linhaHorizontal =
                new Line
                {
                    X1 = coordenadas.X,
                    Y1 = coordenadas.Y,

                    X2 =
                        coordenadas.X +
                        (forcaX >= 0
                            ? tamanhoX
                            : -tamanhoX),

                    Y2 = coordenadas.Y,

                    Stroke = Brushes.White,
                    StrokeThickness = 2
                };

            // Componente vertical.
            Line linhaVertical =
                new Line
                {
                    X1 = coordenadas.X,
                    Y1 = coordenadas.Y,

                    X2 = coordenadas.X,

                    Y2 =
                        coordenadas.Y -
                        (forcaY >= 0
                            ? tamanhoY
                            : -tamanhoY),

                    Stroke = Brushes.White,
                    StrokeThickness = 2
                };

            CanvasUniverso.Children.Add(
                linhaHorizontal
            );

            CanvasUniverso.Children.Add(
                linhaVertical
            );
        }


        // =========================================================
        // ENCONTRAR PAR MAIS PRÓXIMO DA COLISÃO
        // =========================================================

        private (
            HologramaGravitacional.Corpo A,
            HologramaGravitacional.Corpo B
        )? EncontrarParMaisProximoDaColisao()
        {
            double menorDistanciaRelativa =
                double.MaxValue;

            (
                HologramaGravitacional.Corpo A,
                HologramaGravitacional.Corpo B
            )? parMaisProximo = null;

            for (
                int i = 0;
                i < universo.Corpos.Count;
                i++)
            {
                for (
                    int j = i + 1;
                    j < universo.Corpos.Count;
                    j++)
                {
                    HologramaGravitacional.Corpo corpoA =
                        universo.Corpos[i];

                    HologramaGravitacional.Corpo corpoB =
                        universo.Corpos[j];

                    double distancia =
                        HologramaGravitacional.CalculosFisicos
                            .CalcularDistancia(
                                corpoA,
                                corpoB
                            );

                    double distanciaColisao =
                        corpoA.Raio +
                        corpoB.Raio;

                    double distanciaRelativa =
                        distancia /
                        distanciaColisao;

                    if (
                        distanciaRelativa <
                        menorDistanciaRelativa)
                    {
                        menorDistanciaRelativa =
                            distanciaRelativa;

                        parMaisProximo =
                            (
                                corpoA,
                                corpoB
                            );
                    }
                }
            }

            return parMaisProximo;
        }
    }
}