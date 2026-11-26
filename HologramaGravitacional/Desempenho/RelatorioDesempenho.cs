using System.Text;

namespace HologramaGravitacional.Desempenho
{
    // Relatório completo da comparação sequencial x paralelo,
    // com os formatos de saída (texto e CSV).
    public sealed record RelatorioDesempenho(
        DateTime GeradoEm,
        int NucleosLogicos,
        string Framework,
        string SistemaOperacional,
        bool CompiladoEmDebug,
        bool DepuradorAnexado,
        int LimiarParalelismo,
        ConfiguracaoBenchmark Configuracao,
        IReadOnlyList<ResultadoCenario> Cenarios,
        double DuracaoSegundos)
    {
        // Larguras das colunas da tabela em texto.
        private static readonly int[] Larguras = { 8, 12, 12, 10, 12, 9, 7 };

        public bool TodosEquivalentes => Cenarios.All(c => c.Equivalente);

        // Relatório completo, para salvar em arquivo.
        public string ParaTexto()
        {
            StringBuilder sb = new StringBuilder();

            sb.AppendLine("==============================================================");
            sb.AppendLine("   RELATÓRIO DE DESEMPENHO: EXECUÇÃO SEQUENCIAL x PARALELA");
            sb.AppendLine("==============================================================");
            sb.AppendLine();

            sb.Append(SecaoAmbiente());
            sb.AppendLine();
            sb.Append(SecaoParametros());
            sb.AppendLine();
            sb.Append(SecaoTabela());
            sb.AppendLine();
            sb.Append(SecaoConclusoes());
            sb.AppendLine();
            sb.Append(SecaoNotas());

            return sb.ToString();
        }

        // Tudo, menos a tabela. Para a interface, que já mostra
        // a tabela numa grade.
        public string ResumoTexto()
        {
            StringBuilder sb = new StringBuilder();

            sb.Append(SecaoConclusoes());
            sb.AppendLine();
            sb.Append(SecaoAmbiente());
            sb.AppendLine();
            sb.Append(SecaoParametros());
            sb.AppendLine();
            sb.Append(SecaoNotas());

            return sb.ToString();
        }

        // Uma linha por cenário. Separador ";" e vírgula decimal,
        // para abrir direto no Excel em português.
        public string ParaCsv()
        {
            StringBuilder sb = new StringBuilder();

            sb.AppendLine(
                string.Join(
                    ";",
                    "QuantidadeCorpos",
                    "ParalelismoAplicado",
                    "IteracoesPorTeste",
                    "NucleosLogicos",
                    "TempoSequencialMs",
                    "TempoParaleloMs",
                    "DesvioSequencialMs",
                    "DesvioParaleloMs",
                    "Speedup",
                    "Eficiencia",
                    "GanhoPercentual",
                    "FracaoParalelaEstimada",
                    "FusoesSequencial",
                    "FusoesParalelo",
                    "DiferencaMaximaPosicao",
                    "DiferencaRelativaEnergia",
                    "Equivalente"
                )
            );

            foreach (ResultadoCenario c in Cenarios)
            {
                sb.AppendLine(
                    string.Join(
                        ";",
                        c.QuantidadeCorpos.ToString(Formatos.Cultura),
                        c.ParalelismoAplicado ? "sim" : "nao",
                        c.IteracoesPorTeste.ToString(Formatos.Cultura),
                        c.NucleosLogicos.ToString(Formatos.Cultura),
                        Formatos.NumeroCsv(c.TempoSequencialMs, "0.000"),
                        Formatos.NumeroCsv(c.TempoParaleloMs, "0.000"),
                        Formatos.NumeroCsv(c.DesvioSequencialMs, "0.000"),
                        Formatos.NumeroCsv(c.DesvioParaleloMs, "0.000"),
                        Formatos.NumeroCsv(c.Speedup, "0.000"),
                        Formatos.NumeroCsv(c.Eficiencia, "0.000"),
                        Formatos.NumeroCsv(c.GanhoPercentual, "0.0"),
                        Formatos.NumeroCsv(c.FracaoParalelaEstimada, "0.000"),
                        c.FusoesSequencial.ToString(Formatos.Cultura),
                        c.FusoesParalelo.ToString(Formatos.Cultura),
                        Formatos.NumeroCsv(c.DiferencaMaximaPosicao, "0.0000E+00"),
                        Formatos.NumeroCsv(c.DiferencaRelativaEnergia, "0.0000E+00"),
                        c.Equivalente ? "sim" : "nao"
                    )
                );
            }

            return sb.ToString();
        }


        // =========================================================
        // SEÇÕES
        // =========================================================

        private string SecaoAmbiente()
        {
            StringBuilder sb = new StringBuilder();

            sb.AppendLine("AMBIENTE");
            sb.AppendLine($"Gerado em: {GeradoEm:dd/MM/yyyy HH:mm:ss}");
            sb.AppendLine($"Núcleos lógicos: {NucleosLogicos}");
            sb.AppendLine($"Runtime: {Framework}");
            sb.AppendLine($"Sistema: {SistemaOperacional}");
            sb.AppendLine($"Compilação: {(CompiladoEmDebug ? "Debug" : "Release")}");
            sb.AppendLine($"Limiar de paralelismo: {LimiarParalelismo} corpos");

            if (CompiladoEmDebug)
            {
                sb.AppendLine(
                    "AVISO: compilação em Debug. Os tempos não são " +
                    "representativos; compile em Release."
                );
            }

            if (DepuradorAnexado)
            {
                sb.AppendLine(
                    "AVISO: depurador anexado. Execute sem depuração " +
                    "(Ctrl+F5) para tempos confiáveis."
                );
            }

            if (NucleosLogicos < 2)
            {
                sb.AppendLine(
                    "AVISO: apenas 1 núcleo lógico disponível; o " +
                    "paralelismo não tem como trazer ganho."
                );
            }

            return sb.ToString();
        }


        private string SecaoParametros()
        {
            StringBuilder sb = new StringBuilder();

            sb.AppendLine("PARÂMETROS");

            sb.AppendLine(
                "Quantidades de corpos: " +
                string.Join(", ", Configuracao.QuantidadesCorpos)
            );

            sb.AppendLine(
                $"Iterações por teste: {Configuracao.IteracoesPorTeste}"
            );

            sb.AppendLine(
                $"Repetições por modo: {Configuracao.Repeticoes} " +
                "(o resultado é a mediana)"
            );

            sb.AppendLine(
                "Tempo físico por iteração: " +
                Formatos.Numero(Configuracao.TempoFisicoPorIteracao, "0.###") +
                " s"
            );

            sb.AppendLine(
                "Distribuição dos corpos: +/- " +
                Formatos.Numero(Configuracao.TamanhoArea, "N0") +
                " m"
            );

            sb.AppendLine($"Semente: {Configuracao.Semente}");

            sb.AppendLine(
                "Duração da medição: " +
                Formatos.Numero(DuracaoSegundos, "0.0") +
                " s"
            );

            return sb.ToString();
        }


        private string SecaoTabela()
        {
            StringBuilder sb = new StringBuilder();

            sb.AppendLine("RESULTADOS (mediana das repetições)");

            sb.AppendLine(
                Linha(
                    "Corpos",
                    "Seq. (ms)",
                    "Par. (ms)",
                    "Speedup",
                    "Eficiência",
                    "Ganho",
                    "Equiv."
                )
            );

            sb.AppendLine(
                new string('-', Larguras.Sum() + 2 * (Larguras.Length - 1))
            );

            foreach (ResultadoCenario c in Cenarios)
            {
                string linha = Linha(
                    c.QuantidadeCorpos.ToString(Formatos.Cultura),
                    c.SequencialTexto,
                    c.ParaleloTexto,
                    c.SpeedupTexto,
                    c.EficienciaTexto,
                    c.GanhoTexto,
                    c.EquivalenciaTexto
                );

                if (!c.ParalelismoAplicado)
                {
                    linha += "  (abaixo do limiar: os dois modos são sequenciais)";
                }

                sb.AppendLine(linha);
            }

            return sb.ToString();
        }


        private string SecaoConclusoes()
        {
            StringBuilder sb = new StringBuilder();

            sb.AppendLine("CONCLUSÕES");

            List<ResultadoCenario> aplicados =
                Cenarios
                    .Where(c => c.ParalelismoAplicado &&
                                double.IsFinite(c.Speedup))
                    .OrderBy(c => c.QuantidadeCorpos)
                    .ToList();

            if (aplicados.Count == 0)
            {
                sb.AppendLine(
                    $"- Nenhum cenário atingiu o limiar de paralelismo " +
                    $"({LimiarParalelismo} corpos). O modo paralelo usou o " +
                    "laço sequencial em todos, então não há o que comparar."
                );
            }
            else
            {
                ResultadoCenario melhor =
                    aplicados.OrderByDescending(c => c.Speedup).First();

                string sentido =
                    melhor.GanhoPercentual >= 0 ? "menor" : "maior";

                sb.AppendLine(
                    $"- Melhor resultado: {melhor.SpeedupTexto} com " +
                    $"{melhor.QuantidadeCorpos} corpos (tempo " +
                    Formatos.Numero(Math.Abs(melhor.GanhoPercentual), "0.0") +
                    $"% {sentido} que o sequencial)."
                );

                ResultadoCenario? primeiroVantajoso =
                    aplicados.FirstOrDefault(c => c.Speedup > 1.0);

                if (primeiroVantajoso == null)
                {
                    sb.AppendLine(
                        "- O paralelismo não foi mais rápido em nenhuma das " +
                        "quantidades testadas. Com poucos corpos, o custo de " +
                        "criar as partições pode superar o ganho."
                    );
                }
                else
                {
                    sb.AppendLine(
                        "- O paralelismo passou a compensar a partir de " +
                        $"{primeiroVantajoso.QuantidadeCorpos} corpos " +
                        "(entre as quantidades testadas)."
                    );

                    List<int> maisLentos =
                        aplicados
                            .Where(c => c.Speedup < 1.0)
                            .Select(c => c.QuantidadeCorpos)
                            .ToList();

                    if (maisLentos.Count > 0)
                    {
                        sb.AppendLine(
                            "- Com " + string.Join(", ", maisLentos) +
                            " corpos, o modo paralelo foi mais lento que o " +
                            "sequencial."
                        );
                    }
                }

                ResultadoCenario maior = aplicados.Last();

                double fracao = maior.FracaoParalelaEstimada;

                if (double.IsFinite(fracao))
                {
                    sb.AppendLine(
                        $"- Com {maior.QuantidadeCorpos} corpos, cerca de " +
                        Formatos.Numero(fracao * 100.0, "0") +
                        "% do tempo foi paralelizável (estimativa pela lei " +
                        "de Amdahl a partir do ganho medido). O restante, " +
                        "como a detecção de colisões e a atualização das " +
                        "posições, roda em sequência e limita o ganho máximo."
                    );
                }
            }

            if (TodosEquivalentes)
            {
                double maiorDiferencaPosicao =
                    Cenarios.Max(c => c.DiferencaMaximaPosicao);

                double maiorDiferencaEnergia =
                    Cenarios.Max(c => c.DiferencaRelativaEnergia);

                sb.AppendLine(
                    "- Os dois modos chegaram ao mesmo resultado físico em " +
                    "todos os cenários (maior diferença de posição: " +
                    Formatos.Numero(maiorDiferencaPosicao, "0.0E+00") +
                    " m; maior diferença relativa de energia: " +
                    Formatos.Numero(maiorDiferencaEnergia, "0.0E+00") +
                    ")."
                );
            }
            else
            {
                int divergentes = Cenarios.Count(c => !c.Equivalente);

                sb.AppendLine(
                    $"- ATENÇÃO: em {divergentes} cenário(s) os resultados " +
                    "físicos divergiram entre os modos. Confira a coluna " +
                    "Equiv. antes de confiar nos tempos."
                );
            }

            return sb.ToString();
        }


        private string SecaoNotas()
        {
            StringBuilder sb = new StringBuilder();

            sb.AppendLine("NOTAS");

            sb.AppendLine(
                "- Tempo medido: ExecutarIteracao + cálculo de momento " +
                "linear, centro de massa e energia mecânica, o mesmo ciclo " +
                "do simulador. Console, espera entre iterações e banco de " +
                "dados ficam de fora."
            );

            sb.AppendLine(
                "- Speedup = tempo sequencial / tempo paralelo. " +
                "Eficiência = speedup / núcleos lógicos. " +
                "Ganho = redução percentual do tempo."
            );

            sb.AppendLine(
                "- Os dois modos partem dos mesmos corpos iniciais (mesma " +
                "semente). Antes de medir, há uma rodada de aquecimento " +
                "descartada."
            );

            sb.AppendLine(
                $"- Abaixo de {LimiarParalelismo} corpos o modo paralelo usa " +
                "o laço sequencial por projeto, então os dois tempos tendem " +
                "a coincidir."
            );

            sb.AppendLine(
                "- Equiv. = mesma quantidade de corpos e de fusões, posições " +
                "coincidentes e energia com diferença relativa abaixo de " +
                Formatos.Numero(BenchmarkParalelismo.ToleranciaRelativa, "0E+00") +
                "."
            );

            sb.AppendLine(
                "- Para tempos confiáveis, feche outros programas durante " +
                "a medição."
            );

            return sb.ToString();
        }


        private static string Linha(params string[] colunas)
        {
            StringBuilder sb = new StringBuilder();

            for (int i = 0; i < colunas.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append("  ");
                }

                sb.Append(colunas[i].PadLeft(Larguras[i]));
            }

            return sb.ToString();
        }
    }
}
