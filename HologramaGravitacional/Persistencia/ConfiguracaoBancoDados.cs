using System.Text.Json;
using MySqlConnector;

namespace HologramaGravitacional.Persistencia
{
    // Decide como o programa se conecta ao MySQL.
    //
    // Ordem de busca:
    // 1. Variável de ambiente HOLOGRAMA_MYSQL (string de conexão completa).
    // 2. Arquivo bancodados.json ao lado do executável.
    //
    // Se o arquivo não existir, ele é criado com valores padrão
    // para o usuário editar (servidor, porta, banco, usuário e senha).
    public static class ConfiguracaoBancoDados
    {
        private const string VariavelAmbiente = "HOLOGRAMA_MYSQL";
        private const string NomeArquivo = "bancodados.json";

        public static string CaminhoArquivo =>
            Path.Combine(AppContext.BaseDirectory, NomeArquivo);

        public static string ObterStringConexao()
        {
            string? doAmbiente =
                Environment.GetEnvironmentVariable(VariavelAmbiente);

            if (!string.IsNullOrWhiteSpace(doAmbiente))
            {
                return doAmbiente;
            }

            DadosConexao dados = LerOuCriarArquivo();

            MySqlConnectionStringBuilder construtor =
                new MySqlConnectionStringBuilder
                {
                    Server = dados.Servidor,
                    Port = (uint)dados.Porta,
                    Database = dados.Banco,
                    UserID = dados.Usuario,
                    Password = dados.Senha,
                    ConnectionTimeout = 5
                };

            return construtor.ConnectionString;
        }

        private static DadosConexao LerOuCriarArquivo()
        {
            string caminho = CaminhoArquivo;

            if (!File.Exists(caminho))
            {
                DadosConexao padrao = new DadosConexao();

                File.WriteAllText(
                    caminho,
                    JsonSerializer.Serialize(
                        padrao,
                        new JsonSerializerOptions
                        {
                            WriteIndented = true
                        }
                    )
                );

                return padrao;
            }

            try
            {
                DadosConexao? dados =
                    JsonSerializer.Deserialize<DadosConexao>(
                        File.ReadAllText(caminho),
                        new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        }
                    );

                return dados ?? new DadosConexao();
            }
            catch (JsonException erro)
            {
                throw new InvalidOperationException(
                    $"O arquivo '{caminho}' está inválido: {erro.Message}",
                    erro
                );
            }
        }

        private sealed class DadosConexao
        {
            public string Servidor { get; set; } = "localhost";

            public int Porta { get; set; } = 3306;

            public string Banco { get; set; } = "holograma_gravitacional";

            public string Usuario { get; set; } = "root";

            public string Senha { get; set; } = "";
        }
    }
}
