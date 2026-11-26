using HologramaGravitacional;
using HologramaGravitacional.Desempenho;
using HologramaGravitacional.Persistencia;
using System.Collections.Generic;
using System.Text;

namespace HologramaGravitacional
{
    internal class Program
    {
        static void Main(string[] args)
        {
            // ============================================================
            // CONFIGURAÇÃO INICIAL
            // ============================================================



            Universo universo;

            // NOVO (N2 - BD II): parâmetros da sessão a ser gravada no
            // banco. Preenchidos conforme a opção escolhida; ficam nulos
            // quando a opção não grava (ex.: relatório de desempenho).
            NovaSessao? novaSessao = null;

            // ============================================================
            // ESCOLHA DO USUÁRIO
            // ============================================================

            Console.WriteLine("==============================================");
            Console.WriteLine("          HOLOGRAMA GRAVITACIONAL");
            Console.WriteLine("==============================================");

            Console.WriteLine();
            Console.WriteLine("1 - Criar novo Universo");
            Console.WriteLine("2 - Executar cenário de teste de colisão");
            Console.WriteLine("3 - Relatório de desempenho (sequencial x paralelo)");

            Console.WriteLine();
            Console.Write("Escolha uma opção: ");

            string? opcao = Console.ReadLine();

            // ============================================================
            // CRIAÇÃO DE UM NOVO UNIVERSO
            // ============================================================

            if (opcao == "1")
            {
                Console.WriteLine();
                Console.Write(
                "Digite a quantidade de corpos que deseja gerar: "
                );

                string? entradaQuantidade =
                Console.ReadLine();

                if (!int.TryParse(
                entradaQuantidade,
                out int quantidadeCorpos
                ) || quantidadeCorpos <= 0)
                {
                    Console.WriteLine();
                    Console.WriteLine(
                    "Quantidade de corpos inválida."
                    );

                    return;

                }

                Console.Write(
                "Digite a quantidade de iterações: "
                );

                string? entradaIteracoes =
                Console.ReadLine();

                if (!int.TryParse(
                entradaIteracoes,
                out int quantidadeIteracoes
                ) || quantidadeIteracoes <= 0)
                {
                    Console.WriteLine();
                    Console.WriteLine(
                    "Quantidade de iterações inválida."
                    );

                    return;


                }


                // Tempo físico representado por cada iteração.
                // Unidade: segundos.
                double tempoEntreIteracoes = 0.05;

                // Define o tamanho da região onde os corpos
                // serão distribuídos inicialmente.
                // Unidade: metros.
                double tamanhoArea = 1_000_000;

                universo = new Universo();

                universo.QuantidadeIteracoes =
                    quantidadeIteracoes;

                universo.TempoEntreIteracoes =
                    tempoEntreIteracoes;

                // ========================================================
                // GERAÇÃO DOS CORPOS
                // ========================================================

                GeradorCorpos gerador =
                    new GeradorCorpos();

                List<Corpo> corpos =
                    gerador.Gerar(
                        quantidadeCorpos,
                        tamanhoArea
                    );

                foreach (Corpo corpo in corpos)
                {
                    universo.AdicionarCorpo(corpo);
                }

                // NOVO (N2 - BD II): descreve esta sessão para o banco.
                novaSessao = new NovaSessao(
                    QuantidadeCorpos: quantidadeCorpos,
                    QuantidadeIteracoes: quantidadeIteracoes,
                    TempoFisicoPorIteracao: tempoEntreIteracoes,
                    IntervaloVisual: tempoEntreIteracoes,
                    GerarCorposAleatoriamente: true,
                    IniciarComVelocidadeZero: false
                );

            }

            else if (opcao == "2")
            {
                Console.WriteLine();
                Console.WriteLine("==============================================");
                Console.WriteLine("      CENÁRIO DE TESTE DE COLISÃO");
                Console.WriteLine("==============================================");

                universo = new Universo();

                // Define uma quantidade suficiente de iterações
                // para permitir a aproximação dos corpos.
                universo.QuantidadeIteracoes = 20;

                // Cada iteração representa 1 segundo.
                universo.TempoEntreIteracoes = 1.0;

                // Os corpos possuem a mesma massa e densidade para
                // facilitar a análise do comportamento da colisão.
                Corpo corpoA = new Corpo(
                    "Teste-A",
                    1e12,
                    1000,
                    -1000,
                    0,
                    100,
                    0
                );

                Corpo corpoB = new Corpo(
                    "Teste-B",
                    1e12,
                    1000,
                    1000,
                    0,
                    -100,
                    0
                );

                universo.AdicionarCorpo(corpoA);
                universo.AdicionarCorpo(corpoB);

                Console.WriteLine();
                Console.WriteLine("Cenário criado com dois corpos.");
                Console.WriteLine(
                    "Os corpos estão se movendo um em direção ao outro."
                );

                Console.WriteLine(
                    $"Raio do corpo A: {corpoA.Raio:E3} m"
                );

                Console.WriteLine(
                    $"Raio do corpo B: {corpoB.Raio:E3} m"
                );

                Console.WriteLine();
                Console.WriteLine("Estado inicial:");

                Console.WriteLine(
                    $"{corpoA.Nome} | X: {corpoA.PosX:F2} m | " +
                    $"VX: {corpoA.VelX:F2} m/s"
                );

                Console.WriteLine(
                    $"{corpoB.Nome} | X: {corpoB.PosX:F2} m | " +
                    $"VX: {corpoB.VelX:F2} m/s"
                );

                // NOVO (N2 - BD II): descreve esta sessão para o banco.
                novaSessao = new NovaSessao(
                    QuantidadeCorpos: universo.QuantidadeCorpos,
                    QuantidadeIteracoes: universo.QuantidadeIteracoes,
                    TempoFisicoPorIteracao: universo.TempoEntreIteracoes,
                    IntervaloVisual: universo.TempoEntreIteracoes,
                    GerarCorposAleatoriamente: false,
                    IniciarComVelocidadeZero: false
                );
            }




            // ============================================================
            // RELATÓRIO DE DESEMPENHO (SEQUENCIAL x PARALELO)
            // ============================================================

            else if (opcao == "3")
            {
                ExecutarRelatorioDesempenho();

                return;
            }

            // ============================================================
            // OPÇÃO INVÁLIDA
            // ============================================================

            else
            {
                Console.WriteLine();
                Console.WriteLine("Opção inválida.");

                return;
            }



            // ============================================================
            // INFORMAÇÕES DO UNIVERSO
            // ============================================================

            Console.WriteLine();

            Console.WriteLine(
                $"Quantidade de corpos: " +
                $"{universo.QuantidadeCorpos}"
            );

            Console.WriteLine(
                $"Quantidade de iterações: " +
                $"{universo.QuantidadeIteracoes}"
            );

            Console.WriteLine(
                $"Tempo entre iterações: " +
                $"{universo.TempoEntreIteracoes} s"
            );

            // ============================================================
            // NOVO (N2 - BD II): ABERTURA DA SESSÃO NO BANCO
            //
            // Cria o repositório e abre a sessão (grava uma linha em
            // 'sessoes'). Se o banco estiver indisponível, avisa e segue
            // sem gravar — a simulação roda normalmente na tela.
            // ============================================================

            RepositorioSessoes? repositorio = null;
            long? sessaoId = null;

            if (novaSessao != null)
            {
                try
                {
                    repositorio = new RepositorioSessoes();

                    sessaoId = repositorio
                        .CriarSessaoAsync(novaSessao)
                        .GetAwaiter()
                        .GetResult();

                    Console.WriteLine();
                    Console.WriteLine(
                        $"Sessão {sessaoId} registrada no banco de dados."
                    );
                }
                catch (Exception erro)
                {
                    repositorio = null;
                    sessaoId = null;

                    Console.WriteLine();
                    Console.WriteLine(
                        "[Aviso] Não foi possível registrar a sessão no " +
                        "banco de dados. A simulação vai rodar sem " +
                        "gravar. Detalhe: " + erro.Message
                    );
                }
            }

            // ============================================================
            // EXECUÇÃO DA SIMULAÇÃO
            // ============================================================

            // NOVO (N2 - BD II): passa o repositório e a sessão ao
            // simulador, que grava cada iteração.
            Simulador simulador =
                new Simulador(universo, repositorio, sessaoId);

            simulador.Executar();

            // ============================================================
            // NOVO (N2 - BD II): FECHAMENTO DA SESSÃO
            // ============================================================

            if (repositorio != null && sessaoId != null)
            {
                try
                {
                    repositorio
                        .FinalizarSessaoAsync(
                            sessaoId.Value,
                            StatusSessao.Finalizada
                        )
                        .GetAwaiter()
                        .GetResult();
                }
                catch (Exception erro)
                {
                    Console.WriteLine();
                    Console.WriteLine(
                        "[Aviso] Não foi possível marcar a sessão como " +
                        "finalizada: " + erro.Message
                    );
                }
            }

            // ============================================================
            // FINALIZAÇÃO
            // ============================================================

            Console.WriteLine();
            Console.WriteLine("==============================================");
            Console.WriteLine("        SIMULAÇÃO FINALIZADA");
            Console.WriteLine("==============================================");
        }


        // ============================================================
        // RELATÓRIO DE DESEMPENHO (SEQUENCIAL x PARALELO)
        // ============================================================

        private static void ExecutarRelatorioDesempenho()
        {
            Console.WriteLine();
            Console.WriteLine("==============================================");
            Console.WriteLine("   DESEMPENHO: SEQUENCIAL x PARALELO");
            Console.WriteLine("==============================================");
            Console.WriteLine();

            ConfiguracaoBenchmark configuracao;

            try
            {
                Console.Write(
                    "Quantidades de corpos separadas por vírgula [" +
                    ConfiguracaoBenchmark.QuantidadesPadraoTexto +
                    "]: "
                );

                string? entradaCorpos = Console.ReadLine();

                IReadOnlyList<int> quantidades =
                    string.IsNullOrWhiteSpace(entradaCorpos)
                        ? ConfiguracaoBenchmark.Padrao.QuantidadesCorpos
                        : ConfiguracaoBenchmark.LerQuantidades(entradaCorpos);

                int iteracoes = LerInteiro("Iterações por teste", 20);
                int repeticoes = LerInteiro("Repetições por modo", 3);

                configuracao = new ConfiguracaoBenchmark(
                    quantidades,
                    iteracoes,
                    repeticoes
                );

                configuracao.Validar();
            }
            catch (ArgumentException erro)
            {
                Console.WriteLine();
                Console.WriteLine(erro.Message);

                return;
            }

            Console.WriteLine();
            Console.WriteLine(
                "Medindo. Pode levar alguns segundos; evite usar o computador."
            );

            RelatorioDesempenho relatorio =
                BenchmarkParalelismo.Executar(
                    configuracao,
                    new ProgressoNoConsole()
                );

            Console.WriteLine();
            Console.WriteLine(relatorio.ParaTexto());

            Console.Write("Salvar o relatório em arquivo (TXT e CSV)? (s/N): ");

            string? resposta = Console.ReadLine();

            if (string.Equals(
                resposta?.Trim(),
                "s",
                StringComparison.OrdinalIgnoreCase))
            {
                string nomeBase =
                    $"relatorio_desempenho_{DateTime.Now:yyyyMMdd_HHmmss}";

                File.WriteAllText(
                    nomeBase + ".txt",
                    relatorio.ParaTexto(),
                    new UTF8Encoding(true)
                );

                File.WriteAllText(
                    nomeBase + ".csv",
                    relatorio.ParaCsv(),
                    new UTF8Encoding(true)
                );

                Console.WriteLine(
                    $"Salvo em {Path.GetFullPath(nomeBase)}.txt e .csv"
                );
            }
        }


        private static int LerInteiro(string rotulo, int padrao)
        {
            Console.Write($"{rotulo} [{padrao}]: ");

            string? entrada = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(entrada))
            {
                return padrao;
            }

            if (!int.TryParse(entrada.Trim(), out int valor))
            {
                throw new ArgumentException(
                    $"{rotulo}: informe um número inteiro."
                );
            }

            return valor;
        }


        // Escreve o andamento na própria thread da medição, entre uma
        // rodada e outra, então não interfere nos tempos medidos.
        private sealed class ProgressoNoConsole : IProgress<ProgressoBenchmark>
        {
            public void Report(ProgressoBenchmark valor)
            {
                Console.WriteLine(
                    $"  [{valor.Etapa}/{valor.TotalEtapas}] {valor.Descricao}"
                );
            }
        }
    }

}