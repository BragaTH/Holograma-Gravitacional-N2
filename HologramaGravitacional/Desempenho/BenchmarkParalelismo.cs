using System.Diagnostics;
using System.Runtime.InteropServices;

namespace HologramaGravitacional.Desempenho
{
    // Mede o tempo de execução da simulação com e sem paralelismo,
    // partindo dos mesmos corpos iniciais, e confere se os dois modos
    // chegam ao mesmo resultado físico.
    //
    // O que é cronometrado em cada iteração é o mesmo ciclo do Simulador:
    // ExecutarIteracao + momento linear + centro de massa + energia
    // mecânica. Console, espera entre iterações e banco de dados ficam
    // de fora, porque não dependem do paralelismo.
    //
    // O método é síncrono e pesado: na interface, chame-o com Task.Run.
    public static class BenchmarkParalelismo
    {
        // Diferença relativa máxima aceita entre os dois modos.
        // Somas feitas em ordem diferente (paralelo) mudam só os
        // últimos dígitos, muito abaixo deste valor.
        public const double ToleranciaRelativa = 1e-9;

        // Iterações descartadas antes de medir (JIT e pool de threads).
        private const int IteracoesAquecimento = 2;

#if DEBUG
        private const bool CompiladoEmDebug = true;
#else
        private const bool CompiladoEmDebug = false;
#endif

        public static RelatorioDesempenho Executar(
            ConfiguracaoBenchmark configuracao,
            IProgress<ProgressoBenchmark>? progresso = null,
            CancellationToken cancelamento = default)
        {
            configuracao.Validar();

            int[] quantidades =
                configuracao.QuantidadesCorpos
                    .Distinct()
                    .OrderBy(n => n)
                    .ToArray();

            int nucleos = Environment.ProcessorCount;

            // Por quantidade de corpos: 2 rodadas de aquecimento
            // (uma por modo) e 2 rodadas por repetição.
            int etapasPorCenario = 2 + 2 * configuracao.Repeticoes;
            int totalEtapas = quantidades.Length * etapasPorCenario;
            int etapa = 0;

            void Avancar(string descricao)
            {
                etapa++;

                progresso?.Report(
                    new ProgressoBenchmark(etapa, totalEtapas, descricao)
                );
            }

            ConfiguracaoBenchmark aquecimento =
                configuracao with { IteracoesPorTeste = IteracoesAquecimento };

            long inicioTotal = Stopwatch.GetTimestamp();

            List<ResultadoCenario> cenarios = new List<ResultadoCenario>();

            foreach (int n in quantidades)
            {
                cancelamento.ThrowIfCancellationRequested();

                // Os mesmos corpos iniciais são usados nos dois modos.
                List<Corpo> modelo =
                    new GeradorCorpos(configuracao.Semente + n)
                        .Gerar(n, configuracao.TamanhoArea);

                Medir(modelo, aquecimento, false, cancelamento);
                Avancar($"{n} corpos: aquecimento sequencial");

                Medir(modelo, aquecimento, true, cancelamento);
                Avancar($"{n} corpos: aquecimento paralelo");

                List<Medicao> sequenciais = new List<Medicao>();
                List<Medicao> paralelas = new List<Medicao>();

                for (int r = 0; r < configuracao.Repeticoes; r++)
                {
                    // A ordem alterna a cada repetição, para que o
                    // aquecimento do processador e o estado do cache
                    // não favoreçam sempre o mesmo modo.
                    Medicao sequencial;
                    Medicao paralela;

                    if (r % 2 == 0)
                    {
                        sequencial = Medir(modelo, configuracao, false, cancelamento);
                        Avancar($"{n} corpos: sequencial ({r + 1}/{configuracao.Repeticoes})");

                        paralela = Medir(modelo, configuracao, true, cancelamento);
                        Avancar($"{n} corpos: paralelo ({r + 1}/{configuracao.Repeticoes})");
                    }
                    else
                    {
                        paralela = Medir(modelo, configuracao, true, cancelamento);
                        Avancar($"{n} corpos: paralelo ({r + 1}/{configuracao.Repeticoes})");

                        sequencial = Medir(modelo, configuracao, false, cancelamento);
                        Avancar($"{n} corpos: sequencial ({r + 1}/{configuracao.Repeticoes})");
                    }

                    sequenciais.Add(sequencial);
                    paralelas.Add(paralela);
                }

                cenarios.Add(
                    MontarCenario(
                        n,
                        nucleos,
                        configuracao,
                        sequenciais,
                        paralelas
                    )
                );
            }

            double duracao =
                Stopwatch.GetElapsedTime(inicioTotal).TotalSeconds;

            return new RelatorioDesempenho(
                GeradoEm: DateTime.Now,
                NucleosLogicos: nucleos,
                Framework: RuntimeInformation.FrameworkDescription,
                SistemaOperacional: RuntimeInformation.OSDescription,
                CompiladoEmDebug: CompiladoEmDebug,
                DepuradorAnexado: Debugger.IsAttached,
                LimiarParalelismo: CalculosFisicos.LimiarParalelismo,
                Configuracao: configuracao with { QuantidadesCorpos = quantidades },
                Cenarios: cenarios,
                DuracaoSegundos: duracao
            );
        }


        // =========================================================
        // MEDIÇÃO
        // =========================================================

        // Resultado de uma rodada cronometrada.
        private sealed record Medicao(
            double Milissegundos,
            int Corpos,
            int Fusoes,
            double Energia,
            double[] Posicoes);


        private static Medicao Medir(
            IReadOnlyList<Corpo> modelo,
            ConfiguracaoBenchmark configuracao,
            bool paralelo,
            CancellationToken cancelamento)
        {
            Universo universo =
                CriarUniverso(modelo, configuracao, paralelo);

            // Coleta o lixo antes de cronometrar, para que uma coleta
            // pendente não caia dentro da medição.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            double energia = 0;

            long inicio = Stopwatch.GetTimestamp();

            for (int i = 0; i < configuracao.IteracoesPorTeste; i++)
            {
                cancelamento.ThrowIfCancellationRequested();

                universo.ExecutarIteracao(
                    configuracao.TempoFisicoPorIteracao
                );

                // Mesma análise física que o Simulador faz a cada iteração.
                CalculosFisicos.CalcularQuantidadeMovimentoTotal(
                    universo.Corpos,
                    paralelo
                );

                CalculosFisicos.CalcularCentroDeMassaTotal(
                    universo.Corpos,
                    paralelo
                );

                energia = CalculosFisicos.CalcularEnergiaMecanicaTotal(
                    universo.Corpos,
                    paralelo
                );
            }

            double milissegundos =
                Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;

            double[] posicoes = new double[universo.Corpos.Count * 2];

            for (int i = 0; i < universo.Corpos.Count; i++)
            {
                posicoes[2 * i] = universo.Corpos[i].PosX;
                posicoes[2 * i + 1] = universo.Corpos[i].PosY;
            }

            return new Medicao(
                milissegundos,
                universo.Corpos.Count,
                universo.QuantidadeFusoes,
                energia,
                posicoes
            );
        }


        // Cria um Universo novo com cópias dos corpos do modelo,
        // para que cada rodada comece exatamente do mesmo estado.
        private static Universo CriarUniverso(
            IReadOnlyList<Corpo> modelo,
            ConfiguracaoBenchmark configuracao,
            bool paralelo)
        {
            Universo universo = new Universo
            {
                QuantidadeIteracoes = configuracao.IteracoesPorTeste,
                TempoEntreIteracoes = configuracao.TempoFisicoPorIteracao,
                PermitirParalelismo = paralelo,
                Silencioso = true
            };

            foreach (Corpo corpo in modelo)
            {
                universo.AdicionarCorpo(
                    new Corpo(
                        corpo.Nome,
                        corpo.Massa,
                        corpo.Densidade,
                        corpo.PosX,
                        corpo.PosY,
                        corpo.VelX,
                        corpo.VelY
                    )
                );
            }

            return universo;
        }


        // =========================================================
        // RESULTADO DO CENÁRIO
        // =========================================================

        private static ResultadoCenario MontarCenario(
            int quantidadeCorpos,
            int nucleos,
            ConfiguracaoBenchmark configuracao,
            IReadOnlyList<Medicao> sequenciais,
            IReadOnlyList<Medicao> paralelas)
        {
            List<double> temposSequenciais =
                sequenciais.Select(m => m.Milissegundos).ToList();

            List<double> temposParalelos =
                paralelas.Select(m => m.Milissegundos).ToList();

            // Pior diferença entre os dois modos em todas as repetições.
            bool mesmaEstrutura = true;
            double diferencaPosicao = 0;
            double diferencaEnergia = 0;

            for (int r = 0; r < sequenciais.Count; r++)
            {
                Medicao a = sequenciais[r];
                Medicao b = paralelas[r];

                if (a.Corpos != b.Corpos ||
                    a.Fusoes != b.Fusoes ||
                    a.Posicoes.Length != b.Posicoes.Length)
                {
                    mesmaEstrutura = false;

                    continue;
                }

                for (int i = 0; i < a.Posicoes.Length; i++)
                {
                    diferencaPosicao = Math.Max(
                        diferencaPosicao,
                        Math.Abs(a.Posicoes[i] - b.Posicoes[i])
                    );
                }

                double escala = Math.Max(
                    Math.Abs(a.Energia),
                    Math.Abs(b.Energia)
                );

                double relativa =
                    escala > 0
                        ? Math.Abs(a.Energia - b.Energia) / escala
                        : 0;

                diferencaEnergia = Math.Max(diferencaEnergia, relativa);
            }

            if (!mesmaEstrutura)
            {
                diferencaPosicao = double.NaN;
            }

            double toleranciaPosicao =
                ToleranciaRelativa * configuracao.TamanhoArea;

            bool equivalente =
                mesmaEstrutura &&
                diferencaPosicao <= toleranciaPosicao &&
                diferencaEnergia <= ToleranciaRelativa;

            Medicao ultimaSequencial = sequenciais[sequenciais.Count - 1];
            Medicao ultimaParalela = paralelas[paralelas.Count - 1];

            return new ResultadoCenario(
                QuantidadeCorpos: quantidadeCorpos,
                ParalelismoAplicado:
                    quantidadeCorpos >= CalculosFisicos.LimiarParalelismo,
                IteracoesPorTeste: configuracao.IteracoesPorTeste,
                NucleosLogicos: nucleos,
                TempoSequencialMs: Mediana(temposSequenciais),
                TempoParaleloMs: Mediana(temposParalelos),
                DesvioSequencialMs: DesvioPadrao(temposSequenciais),
                DesvioParaleloMs: DesvioPadrao(temposParalelos),
                CorposFinaisSequencial: ultimaSequencial.Corpos,
                CorposFinaisParalelo: ultimaParalela.Corpos,
                FusoesSequencial: ultimaSequencial.Fusoes,
                FusoesParalelo: ultimaParalela.Fusoes,
                DiferencaMaximaPosicao: diferencaPosicao,
                DiferencaRelativaEnergia: diferencaEnergia,
                Equivalente: equivalente
            );
        }


        private static double Mediana(IReadOnlyList<double> valores)
        {
            double[] ordenados = valores.OrderBy(v => v).ToArray();

            int meio = ordenados.Length / 2;

            return ordenados.Length % 2 == 1
                ? ordenados[meio]
                : (ordenados[meio - 1] + ordenados[meio]) / 2.0;
        }


        private static double DesvioPadrao(IReadOnlyList<double> valores)
        {
            if (valores.Count < 2)
            {
                return 0;
            }

            double media = valores.Average();

            double soma = valores.Sum(v => (v - media) * (v - media));

            return Math.Sqrt(soma / (valores.Count - 1));
        }
    }
}
