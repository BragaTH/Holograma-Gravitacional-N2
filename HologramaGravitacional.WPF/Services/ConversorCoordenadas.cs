using System;

namespace HologramaGravitacional.WPF.Services
{
    public class ConversorCoordenadas
    {
        private readonly double tamanhoUniverso;

        // Controla a aproximação visual.
        private double zoom = 1.0;

        // Deslocamento visual do universo na tela.
        private double deslocamentoX;
        private double deslocamentoY;

        public double Zoom => zoom;

        public ConversorCoordenadas(double tamanhoUniverso)
        {
            this.tamanhoUniverso = tamanhoUniverso;
        }

        public (double X, double Y) Converter(
            double posX,
            double posY,
            double larguraTela,
            double alturaTela)
        {
            double tamanhoTela =
                Math.Min(larguraTela, alturaTela);

            double escala =
                tamanhoTela /
                (2 * tamanhoUniverso);

            // Aplica o zoom à escala visual.
            escala *= zoom;

            double centroX =
                larguraTela / 2;

            double centroY =
                alturaTela / 2;

            double telaX =
                centroX +
                (posX * escala) +
                deslocamentoX;

            double telaY =
                centroY -
                (posY * escala) +
                deslocamentoY;

            return (telaX, telaY);
        }

        public void AplicarZoom(
            double fator,
            double larguraTela,
            double alturaTela)
        {
            zoom *= fator;

            // Evita zoom exageradamente afastado
            // ou excessivamente aproximado.
            zoom = Math.Clamp(
                zoom,
                0.1,
                20.0
            );
        }

        public void Mover(
            double deltaX,
            double deltaY)
        {
            deslocamentoX += deltaX;
            deslocamentoY += deltaY;
        }

        public void Resetar()
        {
            zoom = 1.0;
            deslocamentoX = 0;
            deslocamentoY = 0;
        }
    }
}