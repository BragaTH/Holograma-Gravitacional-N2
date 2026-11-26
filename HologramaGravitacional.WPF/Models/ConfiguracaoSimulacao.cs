using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HologramaGravitacional.WPF.Models
{
    public class ConfiguracaoSimulacao
    {
        public int QuantidadeCorpos { get; set; }

        public int QuantidadeIteracoes { get; set; }

        // Quantidade de tempo físico que cada iteração representa.
        public double TempoFisicoPorIteracao { get; set; }

        // Intervalo de tempo real entre duas atualizações visuais.
        public double IntervaloVisual { get; set; }

        public bool GerarCorposAleatoriamente { get; set; }

        public bool IniciarComVelocidadeZero { get; set; }

        public bool CarregarConfiguracao { get; set; }
    }
}