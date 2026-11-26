using System.Data;
using System.Data.Common;
using System.Reflection;
using System.Text;
using HologramaGravitacional;
using MySqlConnector;

namespace HologramaGravitacional.Persistencia
{
    // Grava e consulta, no MySQL, as sessões de simulação e as
    // iterações de cada sessão.
    //
    // ALTERADO (N2 - BD II): modelo normalizado, com índices e limpeza.
    //   sessoes       -> uma linha por sessão (parâmetros, início, fim, status)
    //   corpos        -> atributos fixos de cada corpo (nome, massa, densidade)
    //   iteracoes     -> uma linha por iteração (métricas físicas)
    //   estados_corpo -> posição e velocidade de cada corpo em cada iteração
    //   log_limpeza   -> histórico da limpeza periódica (stored procedure)
    //
    // O banco e as tabelas são criados automaticamente no primeiro uso,
    // executando o script banco/01_criar_banco.sql (embutido no programa).
    // Todos os métodos usam ConfigureAwait(false), então podem ser
    // aguardados com segurança a partir da thread da interface.
    public sealed class RepositorioSessoes
    {
        // Quantidade máxima de linhas por comando INSERT.
        private const int TamanhoLote = 500;

        private const string NomeRecursoEsquema =
            "HologramaGravitacional.criar_banco.sql";

        // ALTERADO (N2 - BD II): estes dois campos passaram a ser
        // estáticos. A tela inicial e a tela de simulação criam, cada uma,
        // o seu RepositorioSessoes; sendo estáticos, o script do esquema
        // roda uma única vez por execução do programa, e não uma vez por
        // instância.
        private static readonly SemaphoreSlim travaEsquema =
            new SemaphoreSlim(1, 1);

        private static bool esquemaPronto;

        private string? stringConexao;

        // =========================================================
        // GRAVAÇÃO
        // =========================================================

        public async Task<long> CriarSessaoAsync(NovaSessao sessao)
        {
            await using MySqlConnection conexao =
                await AbrirConexaoAsync().ConfigureAwait(false);

            await using MySqlCommand comando = new MySqlCommand(
                @"INSERT INTO sessoes (
                    iniciada_em, status, quantidade_corpos_inicial,
                    iteracoes_planejadas, tempo_fisico_por_iteracao,
                    intervalo_visual, gerar_aleatoriamente,
                    velocidade_inicial_zero)
                  VALUES (
                    NOW(3), @status, @corpos,
                    @iteracoes, @tempo,
                    @intervalo, @aleatorio,
                    @velocidadeZero)",
                conexao
            );

            comando.Parameters.AddWithValue("@status", StatusSessao.EmAndamento);
            comando.Parameters.AddWithValue("@corpos", sessao.QuantidadeCorpos);
            comando.Parameters.AddWithValue("@iteracoes", sessao.QuantidadeIteracoes);
            comando.Parameters.AddWithValue("@tempo", ParaBanco(sessao.TempoFisicoPorIteracao));
            comando.Parameters.AddWithValue("@intervalo", ParaBanco(sessao.IntervaloVisual));
            comando.Parameters.AddWithValue("@aleatorio", sessao.GerarCorposAleatoriamente);
            comando.Parameters.AddWithValue("@velocidadeZero", sessao.IniciarComVelocidadeZero);

            await comando.ExecuteNonQueryAsync().ConfigureAwait(false);

            return comando.LastInsertedId;
        }

        // Grava a iteração, os corpos novos e o estado de todos os corpos
        // numa única transação: ou a iteração inteira é salva, ou nada é
        // salvo.
        //
        // ALTERADO (N2 - BD II): a ordem importa por causa das chaves
        // estrangeiras. Primeiro iteracoes, depois corpos (só os novos) e,
        // por último, estados_corpo, que referencia as duas.
        public async Task SalvarIteracaoAsync(
            long sessaoId,
            IteracaoRegistro iteracao)
        {
            await using MySqlConnection conexao =
                await AbrirConexaoAsync().ConfigureAwait(false);

            await using MySqlTransaction transacao =
                (MySqlTransaction)await conexao
                    .BeginTransactionAsync()
                    .ConfigureAwait(false);

            await using (MySqlCommand comando = new MySqlCommand(
                @"INSERT INTO iteracoes (
                    sessao_id, numero, registrada_em, quantidade_corpos,
                    quantidade_fusoes, momento_x, momento_y,
                    centro_massa_x, centro_massa_y, energia_mecanica)
                  VALUES (
                    @sessao, @numero, NOW(3), @corpos,
                    @fusoes, @momentoX, @momentoY,
                    @centroX, @centroY, @energia)",
                conexao,
                transacao))
            {
                comando.Parameters.AddWithValue("@sessao", sessaoId);
                comando.Parameters.AddWithValue("@numero", iteracao.Numero);
                comando.Parameters.AddWithValue("@corpos", iteracao.QuantidadeCorpos);
                comando.Parameters.AddWithValue("@fusoes", iteracao.QuantidadeFusoes);
                comando.Parameters.AddWithValue("@momentoX", ParaBanco(iteracao.MomentoX));
                comando.Parameters.AddWithValue("@momentoY", ParaBanco(iteracao.MomentoY));
                comando.Parameters.AddWithValue("@centroX", ParaBanco(iteracao.CentroMassaX));
                comando.Parameters.AddWithValue("@centroY", ParaBanco(iteracao.CentroMassaY));
                comando.Parameters.AddWithValue("@energia", ParaBanco(iteracao.EnergiaMecanica));

                await comando.ExecuteNonQueryAsync().ConfigureAwait(false);
            }

            await GravarCorposNovosAsync(
                conexao, transacao, sessaoId, iteracao.CorposNovos
            ).ConfigureAwait(false);

            await GravarEstadosAsync(
                conexao, transacao, sessaoId, iteracao.Numero, iteracao.Estados
            ).ConfigureAwait(false);

            await transacao.CommitAsync().ConfigureAwait(false);
        }

        private static async Task GravarCorposNovosAsync(
            MySqlConnection conexao,
            MySqlTransaction transacao,
            long sessaoId,
            IReadOnlyList<CorpoNovoRegistro> corpos)
        {
            for (int inicio = 0; inicio < corpos.Count; inicio += TamanhoLote)
            {
                int fim = Math.Min(inicio + TamanhoLote, corpos.Count);

                StringBuilder sql = new StringBuilder(
                    "INSERT INTO corpos " +
                    "(sessao_id, numero, nome, massa, densidade) VALUES "
                );

                await using MySqlCommand comando =
                    new MySqlCommand(string.Empty, conexao, transacao);

                comando.Parameters.AddWithValue("@sessao", sessaoId);

                for (int i = inicio; i < fim; i++)
                {
                    if (i > inicio)
                    {
                        sql.Append(',');
                    }

                    sql.Append($"(@sessao, @num{i}, @n{i}, @m{i}, @d{i})");

                    CorpoNovoRegistro corpo = corpos[i];

                    comando.Parameters.AddWithValue($"@num{i}", corpo.Numero);
                    comando.Parameters.AddWithValue($"@n{i}", corpo.Nome ?? string.Empty);
                    comando.Parameters.AddWithValue($"@m{i}", ParaBanco(corpo.Massa));
                    comando.Parameters.AddWithValue($"@d{i}", ParaBanco(corpo.Densidade));
                }

                comando.CommandText = sql.ToString();

                await comando.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
        }

        private static async Task GravarEstadosAsync(
            MySqlConnection conexao,
            MySqlTransaction transacao,
            long sessaoId,
            int numeroIteracao,
            IReadOnlyList<EstadoCorpoRegistro> estados)
        {
            for (int inicio = 0; inicio < estados.Count; inicio += TamanhoLote)
            {
                int fim = Math.Min(inicio + TamanhoLote, estados.Count);

                StringBuilder sql = new StringBuilder(
                    "INSERT INTO estados_corpo " +
                    "(sessao_id, iteracao_numero, corpo_numero, " +
                    "pos_x, pos_y, vel_x, vel_y) VALUES "
                );

                await using MySqlCommand comando =
                    new MySqlCommand(string.Empty, conexao, transacao);

                comando.Parameters.AddWithValue("@sessao", sessaoId);
                comando.Parameters.AddWithValue("@iteracao", numeroIteracao);

                for (int i = inicio; i < fim; i++)
                {
                    if (i > inicio)
                    {
                        sql.Append(',');
                    }

                    sql.Append(
                        $"(@sessao, @iteracao, @c{i}, " +
                        $"@px{i}, @py{i}, @vx{i}, @vy{i})"
                    );

                    EstadoCorpoRegistro estado = estados[i];

                    comando.Parameters.AddWithValue($"@c{i}", estado.CorpoNumero);
                    comando.Parameters.AddWithValue($"@px{i}", ParaBanco(estado.PosX));
                    comando.Parameters.AddWithValue($"@py{i}", ParaBanco(estado.PosY));
                    comando.Parameters.AddWithValue($"@vx{i}", ParaBanco(estado.VelX));
                    comando.Parameters.AddWithValue($"@vy{i}", ParaBanco(estado.VelY));
                }

                comando.CommandText = sql.ToString();

                await comando.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
        }

        // Marca o fim da sessão. Só atua em sessões ainda não encerradas,
        // então chamar duas vezes não altera o resultado da primeira.
        public async Task FinalizarSessaoAsync(long sessaoId, string status)
        {
            await using MySqlConnection conexao =
                await AbrirConexaoAsync().ConfigureAwait(false);

            await using MySqlCommand comando = new MySqlCommand(
                @"UPDATE sessoes
                  SET status = @status, finalizada_em = NOW(3)
                  WHERE id = @id AND finalizada_em IS NULL",
                conexao
            );

            comando.Parameters.AddWithValue("@status", status);
            comando.Parameters.AddWithValue("@id", sessaoId);

            await comando.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        // =========================================================
        // CONSULTA
        // =========================================================

        public async Task<IReadOnlyList<SessaoResumo>> ListarSessoesAsync(
            int limite = 200)
        {
            await using MySqlConnection conexao =
                await AbrirConexaoAsync().ConfigureAwait(false);

            // A iteração 0 é o estado inicial e não conta como iteração simulada.
            //
            // ALTERADO (N2 - BD II): o COUNT(*) da subconsulta agora é
            // resolvido pela chave primária (sessao_id, numero) de iteracoes.
            await using MySqlCommand comando = new MySqlCommand(
                @"SELECT
                    s.id,
                    s.iniciada_em,
                    s.finalizada_em,
                    s.status,
                    s.quantidade_corpos_inicial,
                    s.iteracoes_planejadas,
                    s.tempo_fisico_por_iteracao,
                    s.intervalo_visual,
                    (SELECT COUNT(*) FROM iteracoes i
                      WHERE i.sessao_id = s.id AND i.numero > 0)
                  FROM sessoes s
                  ORDER BY s.id DESC
                  LIMIT @limite",
                conexao
            );

            comando.Parameters.AddWithValue("@limite", limite);

            List<SessaoResumo> sessoes = new List<SessaoResumo>();

            await using var leitor =
                await comando.ExecuteReaderAsync().ConfigureAwait(false);

            while (await leitor.ReadAsync().ConfigureAwait(false))
            {
                sessoes.Add(
                    new SessaoResumo(
                        Convert.ToInt64(leitor.GetValue(0)),
                        leitor.GetDateTime(1),
                        leitor.IsDBNull(2) ? null : leitor.GetDateTime(2),
                        leitor.GetString(3),
                        Convert.ToInt32(leitor.GetValue(4)),
                        Convert.ToInt32(leitor.GetValue(5)),
                        LerDouble(leitor, 6),
                        LerDouble(leitor, 7),
                        Convert.ToInt32(leitor.GetValue(8))
                    )
                );
            }

            return sessoes;
        }

        public async Task<IReadOnlyList<IteracaoResumo>> ListarIteracoesAsync(
            long sessaoId)
        {
            await using MySqlConnection conexao =
                await AbrirConexaoAsync().ConfigureAwait(false);

            await using MySqlCommand comando = new MySqlCommand(
                @"SELECT
                    numero, registrada_em, quantidade_corpos,
                    quantidade_fusoes, momento_x, momento_y,
                    centro_massa_x, centro_massa_y, energia_mecanica
                  FROM iteracoes
                  WHERE sessao_id = @sessao
                  ORDER BY numero",
                conexao
            );

            comando.Parameters.AddWithValue("@sessao", sessaoId);

            List<IteracaoResumo> iteracoes = new List<IteracaoResumo>();

            await using var leitor =
                await comando.ExecuteReaderAsync().ConfigureAwait(false);

            while (await leitor.ReadAsync().ConfigureAwait(false))
            {
                iteracoes.Add(
                    new IteracaoResumo(
                        sessaoId,
                        Convert.ToInt32(leitor.GetValue(0)),
                        leitor.GetDateTime(1),
                        Convert.ToInt32(leitor.GetValue(2)),
                        Convert.ToInt32(leitor.GetValue(3)),
                        LerDouble(leitor, 4),
                        LerDouble(leitor, 5),
                        LerDouble(leitor, 6),
                        LerDouble(leitor, 7),
                        LerDouble(leitor, 8)
                    )
                );
            }

            return iteracoes;
        }

        // ALTERADO (N2 - BD II): a iteração agora é identificada por
        // (sessaoId, numeroIteracao) e os atributos fixos vêm de corpos
        // por meio de um JOIN. O filtro por sessao_id + iteracao_numero
        // usa o prefixo da chave primária de estados_corpo: lê só as
        // linhas daquela iteração, que estão juntas no disco.
        public async Task<IReadOnlyList<CorpoNaIteracao>> ListarCorposAsync(
            long sessaoId,
            int numeroIteracao)
        {
            await using MySqlConnection conexao =
                await AbrirConexaoAsync().ConfigureAwait(false);

            await using MySqlCommand comando = new MySqlCommand(
                @"SELECT c.numero, c.nome, c.massa, c.densidade,
                         e.pos_x, e.pos_y, e.vel_x, e.vel_y
                  FROM estados_corpo e
                  JOIN corpos c
                    ON c.sessao_id = e.sessao_id AND c.numero = e.corpo_numero
                  WHERE e.sessao_id = @sessao AND e.iteracao_numero = @iteracao
                  ORDER BY e.corpo_numero",
                conexao
            );

            comando.Parameters.AddWithValue("@sessao", sessaoId);
            comando.Parameters.AddWithValue("@iteracao", numeroIteracao);

            List<CorpoNaIteracao> corpos = new List<CorpoNaIteracao>();

            await using var leitor =
                await comando.ExecuteReaderAsync().ConfigureAwait(false);

            while (await leitor.ReadAsync().ConfigureAwait(false))
            {
                corpos.Add(
                    new CorpoNaIteracao(
                        Convert.ToInt32(leitor.GetValue(0)),
                        leitor.GetString(1),
                        LerDouble(leitor, 2),
                        LerDouble(leitor, 3),
                        LerDouble(leitor, 4),
                        LerDouble(leitor, 5),
                        LerDouble(leitor, 6),
                        LerDouble(leitor, 7)
                    )
                );
            }

            return corpos;
        }

        // NOVO (N2 - BD II): carrega os corpos iniciais de uma sessão
        // (iteração 0) já montados como objetos Corpo, com posição e
        // velocidade exatas. Serve para REPETIR uma simulação: como a
        // física é determinística, partir do mesmo estado inicial
        // reproduz a simulação.
        public async Task<IReadOnlyList<Corpo>> CarregarCorposIniciaisAsync(
            long sessaoId)
        {
            await using MySqlConnection conexao =
                await AbrirConexaoAsync().ConfigureAwait(false);

            await using MySqlCommand comando = new MySqlCommand(
                @"SELECT c.nome, c.massa, c.densidade,
                         e.pos_x, e.pos_y, e.vel_x, e.vel_y
                  FROM estados_corpo e
                  JOIN corpos c
                    ON c.sessao_id = e.sessao_id AND c.numero = e.corpo_numero
                  WHERE e.sessao_id = @sessao AND e.iteracao_numero = 0
                  ORDER BY e.corpo_numero",
                conexao
            );

            comando.Parameters.AddWithValue("@sessao", sessaoId);

            List<Corpo> corpos = new List<Corpo>();

            await using var leitor =
                await comando.ExecuteReaderAsync().ConfigureAwait(false);

            while (await leitor.ReadAsync().ConfigureAwait(false))
            {
                string nome = leitor.GetString(0);
                double massa = Convert.ToDouble(leitor.GetValue(1));
                double densidade = Convert.ToDouble(leitor.GetValue(2));
                double posX = LerDouble(leitor, 3);
                double posY = LerDouble(leitor, 4);
                double velX = LerDouble(leitor, 5);
                double velY = LerDouble(leitor, 6);

                corpos.Add(
                    new Corpo(nome, massa, densidade, posX, posY, velX, velY)
                );
            }

            return corpos;
        }

        // NOVO (N2 - BD II): executa uma das consultas prontas de
        // ConsultasPredefinidas e devolve o resultado como tabela, para
        // ser mostrado numa grade sem precisar de uma classe por consulta.
        //
        // sessaoId e corpoNumero só são usados pelas consultas que
        // declaram UsaSessao / UsaCorpo. Os valores sempre vão como
        // parâmetros (nunca concatenados no texto SQL).
        public async Task<DataTable> ExecutarConsultaAsync(
            ConsultaPredefinida consulta,
            long sessaoId = 0,
            int corpoNumero = 1)
        {
            await using MySqlConnection conexao =
                await AbrirConexaoAsync().ConfigureAwait(false);

            await using MySqlCommand comando =
                new MySqlCommand(consulta.Sql, conexao);

            comando.CommandTimeout = 120;

            if (consulta.UsaSessao)
            {
                comando.Parameters.AddWithValue("@sessao", sessaoId);
            }

            if (consulta.UsaCorpo)
            {
                comando.Parameters.AddWithValue("@corpo", corpoNumero);
            }

            await using var leitor =
                await comando.ExecuteReaderAsync().ConfigureAwait(false);

            DataTable tabela = new DataTable("resultado");

            tabela.Load(leitor);

            return tabela;
        }

        // =========================================================
        // INFRAESTRUTURA
        // =========================================================

        private string ObterStringConexao()
        {
            // Resolvida só no primeiro uso, para que um erro de
            // configuração apareça como falha de gravação e não ao
            // construir a tela.
            stringConexao ??= ConfiguracaoBancoDados.ObterStringConexao();

            return stringConexao;
        }

        private async Task<MySqlConnection> AbrirConexaoAsync()
        {
            await GarantirEsquemaAsync().ConfigureAwait(false);

            MySqlConnection conexao =
                new MySqlConnection(ObterStringConexao());

            try
            {
                await conexao.OpenAsync().ConfigureAwait(false);
            }
            catch
            {
                await conexao.DisposeAsync().ConfigureAwait(false);

                throw;
            }

            return conexao;
        }

        private async Task GarantirEsquemaAsync()
        {
            if (esquemaPronto)
            {
                return;
            }

            await travaEsquema.WaitAsync().ConfigureAwait(false);

            try
            {
                if (esquemaPronto)
                {
                    return;
                }

                await CriarBancoSeNecessarioAsync().ConfigureAwait(false);

                await using MySqlConnection conexao =
                    new MySqlConnection(ObterStringConexao());

                await conexao.OpenAsync().ConfigureAwait(false);

                await VerificarEsquemaAntigoAsync(conexao).ConfigureAwait(false);

                foreach (string sql in DividirScript(LerScriptEsquema()))
                {
                    try
                    {
                        await using MySqlCommand comando =
                            new MySqlCommand(sql, conexao);

                        await comando.ExecuteNonQueryAsync().ConfigureAwait(false);
                    }
                    catch (MySqlException) when (EhRotinaOuEvento(sql))
                    {
                        // A stored procedure e o evento de limpeza exigem
                        // privilégios (CREATE ROUTINE, EVENT) que o usuário
                        // do banco pode não ter. Sem eles o programa continua
                        // gravando normalmente; só a limpeza automática deixa
                        // de existir. A consulta "Agendamento da limpeza"
                        // mostra se o evento foi criado.
                    }
                }

                esquemaPronto = true;
            }
            finally
            {
                travaEsquema.Release();
            }
        }

        // NOVO (N2 - BD II): a versão anterior do programa criava outro
        // esquema, com os mesmos nomes de tabela (sessoes, iteracoes) mas
        // chaves diferentes. A tabela corpos_iteracao só existe nele.
        // Em vez de apagar dados do usuário, o programa avisa e para.
        private static async Task VerificarEsquemaAntigoAsync(
            MySqlConnection conexao)
        {
            await using MySqlCommand comando = new MySqlCommand(
                @"SELECT COUNT(*) FROM information_schema.TABLES
                  WHERE table_schema = DATABASE()
                    AND table_name = 'corpos_iteracao'",
                conexao
            );

            object? total =
                await comando.ExecuteScalarAsync().ConfigureAwait(false);

            if (Convert.ToInt64(total) > 0)
            {
                throw new InvalidOperationException(
                    "O banco ainda tem o esquema da versão anterior do " +
                    "programa (tabela corpos_iteracao). Execute o script " +
                    "banco/00_remover_esquema_antigo.sql (ele apaga as " +
                    "sessões antigas) ou aponte o programa para outro " +
                    "banco em bancodados.json."
                );
            }
        }

        private static bool EhRotinaOuEvento(string sql)
        {
            string inicio = sql.TrimStart();

            return inicio.StartsWith("CREATE PROCEDURE", StringComparison.OrdinalIgnoreCase)
                || inicio.StartsWith("DROP PROCEDURE", StringComparison.OrdinalIgnoreCase)
                || inicio.StartsWith("CREATE EVENT", StringComparison.OrdinalIgnoreCase);
        }

        private static string LerScriptEsquema()
        {
            Assembly assembly = typeof(RepositorioSessoes).Assembly;

            using Stream? fluxo =
                assembly.GetManifestResourceStream(NomeRecursoEsquema);

            if (fluxo == null)
            {
                throw new InvalidOperationException(
                    "O script do banco (banco/01_criar_banco.sql) não " +
                    "está embutido no programa."
                );
            }

            using StreamReader leitor =
                new StreamReader(fluxo, Encoding.UTF8);

            return leitor.ReadToEnd();
        }

        // Divide o script em comandos. Entende o comando DELIMITER (usado
        // nas stored procedures, que têm ";" no corpo) e ignora
        // CREATE DATABASE e USE: o banco já foi escolhido na string de
        // conexão. Linhas de comentário fora de um comando são puladas.
        // Regra para o script: dentro de um comando, uma linha de
        // comentário não pode terminar com o delimitador em uso.
        internal static IReadOnlyList<string> DividirScript(string script)
        {
            List<string> comandos = new List<string>();

            string delimitador = ";";

            StringBuilder atual = new StringBuilder();

            foreach (string linhaBruta in script.Split('\n'))
            {
                string linha = linhaBruta.TrimEnd('\r');

                string aparada = linha.Trim();

                if (aparada.StartsWith(
                        "DELIMITER ",
                        StringComparison.OrdinalIgnoreCase))
                {
                    delimitador = aparada.Substring("DELIMITER ".Length).Trim();

                    continue;
                }

                if (atual.Length == 0 &&
                    (aparada.Length == 0 || aparada.StartsWith("--")))
                {
                    continue;
                }

                atual.AppendLine(linha);

                if (!aparada.EndsWith(delimitador, StringComparison.Ordinal))
                {
                    continue;
                }

                string comando = atual.ToString().Trim();

                atual.Clear();

                comando = comando
                    .Substring(0, comando.Length - delimitador.Length)
                    .Trim();

                if (comando.Length == 0 ||
                    comando.StartsWith("CREATE DATABASE", StringComparison.OrdinalIgnoreCase) ||
                    comando.StartsWith("USE ", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                comandos.Add(comando);
            }

            return comandos;
        }

        private async Task CriarBancoSeNecessarioAsync()
        {
            MySqlConnectionStringBuilder construtor =
                new MySqlConnectionStringBuilder(ObterStringConexao());

            string banco = construtor.Database;

            if (string.IsNullOrWhiteSpace(banco))
            {
                return;
            }

            // Conecta ao servidor sem escolher banco para poder criá-lo.
            construtor.Database = string.Empty;

            try
            {
                await using MySqlConnection conexao =
                    new MySqlConnection(construtor.ConnectionString);

                await conexao.OpenAsync().ConfigureAwait(false);

                await using MySqlCommand comando = new MySqlCommand(
                    "CREATE DATABASE IF NOT EXISTS `" +
                    banco.Replace("`", "``") +
                    "` CHARACTER SET utf8mb4",
                    conexao
                );

                await comando.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
            catch (MySqlException)
            {
                // Sem permissão para criar o banco: segue em frente.
                // Se ele não existir, a conexão seguinte informa o erro.
            }
        }

        // O MySQL não armazena NaN nem infinito em colunas DOUBLE.
        // Esses valores (que podem surgir numa simulação instável)
        // são gravados como NULL.
        private static object ParaBanco(double valor)
        {
            if (double.IsFinite(valor))
            {
                return valor;
            }

            return DBNull.Value;
        }

        private static double LerDouble(DbDataReader leitor, int indice)
        {
            return leitor.IsDBNull(indice)
                ? double.NaN
                : Convert.ToDouble(leitor.GetValue(indice));
        }
    }
}