using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HologramaGravitacional
{
    public class Universo
    {

        private readonly List<Corpo> corpos;
        public IReadOnlyList<Corpo> Corpos => corpos;
        public int QuantidadeFusoes { get; private set; }
        public int QuantidadeCorpos
        {
            get { return corpos.Count; }
        }

        public int QuantidadeIteracoes { get; set; }

        public double TempoEntreIteracoes { get; set; }

        public bool OcorreuFusao { get; private set; }

        // Quando falso, as iterações deste Universo rodam sempre no
        // laço sequencial, mesmo acima do limiar de paralelismo.
        // Usado pelo relatório de desempenho para comparar os dois modos.
        public bool PermitirParalelismo { get; set; } = true;

        // Quando verdadeiro, não escreve mensagens no console
        // (por exemplo, o aviso de colisão), para não interferir
        // na medição de tempo.
        public bool Silencioso { get; set; }

        public Universo()
        {
            corpos = new List<Corpo>();
        }
        public void AdicionarCorpo(Corpo corpo)
        {
            corpos.Add(corpo);
        }
        public (double X, double Y) CalcularAceleracaoResultante(Corpo corpoAlvo)
        {
            double forcaTotalX = 0;
            double forcaTotalY = 0;

            foreach (Corpo outroCorpo in corpos)
            {
                if (outroCorpo == corpoAlvo)
                {
                    continue;
                }

                var forca = CalculosFisicos.CalcularForcaComponentes(
                    corpoAlvo,
                    outroCorpo
                );

                forcaTotalX += forca.X;
                forcaTotalY += forca.Y;
            }

            return CalculosFisicos.CalcularAceleracao(
                corpoAlvo,
                forcaTotalX,
                forcaTotalY
            );
        }
        public void ExecutarIteracao(double deltaTempo)
        {
            // Calcula a aceleração de cada corpo considerando
            // a atração gravitacional dos demais corpos.
            // A aceleração depende só das posições atuais, então
            // cada corpo pode ser calculado numa partição própria.
            // As velocidades são gravadas depois: enquanto uma
            // partição lê o estado, nenhuma outra o altera.
            if (PermitirParalelismo &&
                corpos.Count >= CalculosFisicos.LimiarParalelismo)
            {
                var aceleracoes = new (double X, double Y)[corpos.Count];

                Parallel.For(0, corpos.Count, i =>
                {
                    aceleracoes[i] =
                        CalcularAceleracaoResultante(corpos[i]);
                });

                // Parallel.For só retorna quando todas as partições
                // terminaram de escrever no array de acelerações.
                for (int i = 0; i < corpos.Count; i++)
                {
                    corpos[i].AtualizarVelocidade(
                        aceleracoes[i].X,
                        aceleracoes[i].Y,
                        deltaTempo
                    );
                }
            }
            else
            {
                foreach (Corpo corpo in corpos)
                {
                    var aceleracao = CalcularAceleracaoResultante(corpo);

                    corpo.AtualizarVelocidade(
                        aceleracao.X,
                        aceleracao.Y,
                        deltaTempo
                    );
                }
            }

            // Atualiza a posição de todos os corpos depois
            // que as velocidades foram calculadas.
            foreach (Corpo corpo in corpos)
            {
                corpo.AtualizarPosicao(deltaTempo);
            }

            // Verifica e trata possíveis colisões após
            // a atualização das posições.
            TratarColisoes();
        }
        public bool ExisteColisao(Corpo corpoA, Corpo corpoB)
        {
            double distancia =
                CalculosFisicos.CalcularDistancia(corpoA, corpoB);

            double distanciaColisao =
                corpoA.Raio + corpoB.Raio;

            return distancia <= distanciaColisao;
        }
        public (Corpo A, Corpo B)? EncontrarColisao()
        {
            for (int i = 0; i < corpos.Count; i++)
            {
                for (int j = i + 1; j < corpos.Count; j++)
                {
                    Corpo corpoA = corpos[i];
                    Corpo corpoB = corpos[j];

                    if (ExisteColisao(corpoA, corpoB))
                    {
                        return (corpoA, corpoB);
                    }
                }
            }

            return null;
        }
        public void FundirCorpos(Corpo corpoA, Corpo corpoB)
        {
            // Cria o novo corpo resultante da fusão.
            Corpo corpoResultante =
            CalculosFisicos.CriarCorpoResultante(
            corpoA,
            corpoB
            );

            // Remove os dois corpos que colidiram.
            corpos.Remove(corpoA);
            corpos.Remove(corpoB);

            // Adiciona o corpo resultante ao Universo.
            corpos.Add(corpoResultante);

            // Registra que ocorreu uma colisão com fusão.
            // Essa informação será utilizada pelo Simulador
            // para interpretar corretamente a variação da energia.
            OcorreuFusao = true;
            QuantidadeFusoes++;

        }
        public void TratarColisoes()
        {
            while (true)
            {
                // Procura dois corpos que estejam em situação de colisão.
                var colisao = EncontrarColisao();

                // Se não houver colisão, não há mais nada para tratar.
                if (!colisao.HasValue)
                {
                    break;
                }

                Corpo corpoA = colisao.Value.A;
                Corpo corpoB = colisao.Value.B;

                if (!Silencioso)
                {
                    Console.WriteLine(
                        $"Colisão detectada: {corpoA.Nome} + {corpoB.Nome}"
                    );
                }

                // Os dois corpos são substituídos por um único
                // corpo resultante da conservação da massa e
                // da quantidade de movimento.
                FundirCorpos(corpoA, corpoB);
            }
        }        
            public (double X, double Y) CalcularForcaResultante(Corpo corpoAlvo)
        {
            double forcaTotalX = 0;
            double forcaTotalY = 0;

            foreach (Corpo outroCorpo in corpos)
            {
                if (outroCorpo == corpoAlvo)
                    continue;

                var forca = CalculosFisicos.CalcularForcaComponentes(
                    corpoAlvo,
                    outroCorpo
                );

                forcaTotalX += forca.X;
                forcaTotalY += forca.Y;
            }

            return (forcaTotalX, forcaTotalY);
        }

    }
}
