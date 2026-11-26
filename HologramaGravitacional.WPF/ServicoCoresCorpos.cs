
using System.Windows.Media;

namespace HologramaGravitacional.WPF.Services
{
    internal class ServicoCoresCorpos
    {
        public static Brush ObterCor(double massa)
        {
            if (massa < 5e12)
                return Brushes.DeepSkyBlue;

            if (massa < 6e12)
                return Brushes.LimeGreen;

            if (massa < 9e12)
                return Brushes.Orange;

            return Brushes.OrangeRed;
        }
    }
}

