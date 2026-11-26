using System.Globalization;

namespace HologramaGravitacional.Desempenho
{
    // Parâmetros do relatório de desempenho (sequencial x paralelo).
    public sealed record ConfiguracaoBenchmark(
        IReadOnlyList<int> QuantidadesCorpos,
        int IteracoesPorTeste = 20,
        int Repeticoes = 3,
        double TamanhoArea = 1_000_000,
        double TempoFisicoPorIteracao = 0.05,
        int Semente = 12345)
    {
        public const int MinimoCorpos = 2;
        public const int MaximoCorpos = 5000;
        public const int MaximoIteracoes = 1000;
        public const int MaximoRepeticoes = 25;

        public const string QuantidadesPadraoTexto = "50, 100, 200, 400, 800";

        public static ConfiguracaoBenchmark Padrao =>
            new ConfiguracaoBenchmark(new[] { 50, 100, 200, 400, 800 });

        // Converte um texto como "50, 100; 200" na lista de quantidades.
        public static IReadOnlyList<int> LerQuantidades(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
            {
                throw new ArgumentException(
                    "Informe ao menos uma quantidade de corpos."
                );
            }

            string[] partes = texto.Split(
                new[] { ',', ';', ' ' },
                StringSplitOptions.RemoveEmptyEntries
            );

            List<int> valores = new List<int>();

            foreach (string parte in partes)
            {
                if (!int.TryParse(
                    parte,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int valor))
                {
                    throw new ArgumentException(
                        $"'{parte}' não é uma quantidade de corpos válida."
                    );
                }

                valores.Add(valor);
            }

            return valores;
        }

        // Lança ArgumentException, com mensagem em português,
        // se algum parâmetro estiver fora do permitido.
        public void Validar()
        {
            if (QuantidadesCorpos == null || QuantidadesCorpos.Count == 0)
            {
                throw new ArgumentException(
                    "Informe ao menos uma quantidade de corpos."
                );
            }

            foreach (int n in QuantidadesCorpos)
            {
                if (n < MinimoCorpos || n > MaximoCorpos)
                {
                    throw new ArgumentException(
                        $"Cada quantidade de corpos deve estar entre " +
                        $"{MinimoCorpos} e {MaximoCorpos} (recebido: {n})."
                    );
                }
            }

            if (IteracoesPorTeste < 1 || IteracoesPorTeste > MaximoIteracoes)
            {
                throw new ArgumentException(
                    $"As iterações por teste devem estar entre 1 e " +
                    $"{MaximoIteracoes}."
                );
            }

            if (Repeticoes < 1 || Repeticoes > MaximoRepeticoes)
            {
                throw new ArgumentException(
                    $"As repetições devem estar entre 1 e " +
                    $"{MaximoRepeticoes}."
                );
            }

            if (!(TamanhoArea > 0))
            {
                throw new ArgumentException(
                    "O tamanho da área deve ser maior que zero."
                );
            }

            if (!(TempoFisicoPorIteracao > 0))
            {
                throw new ArgumentException(
                    "O tempo físico por iteração deve ser maior que zero."
                );
            }
        }
    }
}
