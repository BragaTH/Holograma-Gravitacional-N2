using System.Globalization;

namespace HologramaGravitacional.Desempenho
{
    // Andamento da medição, para barra de progresso.
    public sealed record ProgressoBenchmark(
        int Etapa,
        int TotalEtapas,
        string Descricao)
    {
        public double Fracao =>
            TotalEtapas <= 0
                ? 0
                : Math.Clamp((double)Etapa / TotalEtapas, 0.0, 1.0);
    }

    // Resultado da comparação para uma quantidade de corpos.
    public sealed record ResultadoCenario(
        int QuantidadeCorpos,
        bool ParalelismoAplicado,
        int IteracoesPorTeste,
        int NucleosLogicos,
        double TempoSequencialMs,
        double TempoParaleloMs,
        double DesvioSequencialMs,
        double DesvioParaleloMs,
        int CorposFinaisSequencial,
        int CorposFinaisParalelo,
        int FusoesSequencial,
        int FusoesParalelo,
        double DiferencaMaximaPosicao,
        double DiferencaRelativaEnergia,
        bool Equivalente)
    {
        // Quantas vezes o modo paralelo foi mais rápido.
        public double Speedup =>
            TempoParaleloMs > 0
                ? TempoSequencialMs / TempoParaleloMs
                : double.NaN;

        // Speedup dividido pelo número de núcleos. Só tem sentido
        // quando o paralelismo foi de fato aplicado.
        public double Eficiencia =>
            ParalelismoAplicado && NucleosLogicos > 0
                ? Speedup / NucleosLogicos
                : double.NaN;

        // Redução percentual do tempo (negativa se o paralelo foi mais lento).
        public double GanhoPercentual =>
            TempoSequencialMs > 0
                ? (TempoSequencialMs - TempoParaleloMs) /
                  TempoSequencialMs * 100.0
                : double.NaN;

        public double MsPorIteracaoSequencial =>
            IteracoesPorTeste > 0
                ? TempoSequencialMs / IteracoesPorTeste
                : double.NaN;

        public double MsPorIteracaoParalelo =>
            IteracoesPorTeste > 0
                ? TempoParaleloMs / IteracoesPorTeste
                : double.NaN;

        // Estimativa da fração paralelizável pela lei de Amdahl:
        //   S = 1 / ((1 - p) + p / N)   =>   p = (1 - 1/S) / (1 - 1/N)
        // Inclui os custos de sincronização, então é só uma estimativa.
        public double FracaoParalelaEstimada
        {
            get
            {
                double s = Speedup;

                if (!ParalelismoAplicado ||
                    NucleosLogicos < 2 ||
                    !double.IsFinite(s) ||
                    s <= 0)
                {
                    return double.NaN;
                }

                double p =
                    (1.0 - 1.0 / s) /
                    (1.0 - 1.0 / NucleosLogicos);

                return Math.Clamp(p, 0.0, 1.0);
            }
        }

        // ----- Textos para a interface e para os relatórios -----

        public string ModoTexto =>
            ParalelismoAplicado
                ? "paralelo"
                : "sequencial (abaixo do limiar)";

        public string SequencialTexto =>
            Formatos.Numero(TempoSequencialMs, "N1");

        public string ParaleloTexto =>
            Formatos.Numero(TempoParaleloMs, "N1");

        public string SpeedupTexto =>
            double.IsFinite(Speedup)
                ? Formatos.Numero(Speedup, "0.00") + "x"
                : "-";

        public string EficienciaTexto =>
            double.IsFinite(Eficiencia)
                ? Formatos.Numero(Eficiencia * 100.0, "0") + "%"
                : "-";

        public string GanhoTexto =>
            double.IsFinite(GanhoPercentual)
                ? Formatos.Numero(GanhoPercentual, "0.0") + "%"
                : "-";

        public string EquivalenciaTexto =>
            Equivalente ? "sim" : "NÃO";
    }

    internal static class Formatos
    {
        public static readonly CultureInfo Cultura = ObterCultura();

        private static CultureInfo ObterCultura()
        {
            try
            {
                return CultureInfo.GetCultureInfo("pt-BR");
            }
            catch (CultureNotFoundException)
            {
                return CultureInfo.InvariantCulture;
            }
        }

        public static string Numero(double valor, string formato)
        {
            return double.IsFinite(valor)
                ? valor.ToString(formato, Cultura)
                : "-";
        }

        // Para CSV: valor ausente vira célula vazia.
        public static string NumeroCsv(double valor, string formato)
        {
            return double.IsFinite(valor)
                ? valor.ToString(formato, Cultura)
                : string.Empty;
        }
    }
}
