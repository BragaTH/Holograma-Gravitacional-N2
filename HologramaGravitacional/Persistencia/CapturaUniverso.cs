namespace HologramaGravitacional.Persistencia
{
    // Tira uma "fotografia" do Universo para ser gravada no banco.
    // Deve ser chamada na mesma thread que executa as iterações,
    // para que o estado capturado seja consistente.
    //
    // ALTERADO (N2 - BD II): a classe deixou de ser estática. Agora ela
    // precisa lembrar quais corpos já foram vistos na sessão, para gravar
    // os atributos fixos (nome, massa, densidade) só na primeira vez e
    // numerar cada corpo. Por isso deve existir UMA instância por sessão.
    public sealed class CapturaUniverso
    {
        // Corpo -> número dentro da sessão. Corpo não sobrescreve
        // Equals, então a comparação é por referência: um corpo
        // resultante de fusão é um objeto novo e recebe um número novo.
        private readonly Dictionary<Corpo, int> numerosDosCorpos =
            new Dictionary<Corpo, int>();

        private int proximoNumero = 1;

        public IteracaoRegistro Capturar(
            Universo universo,
            int numeroIteracao)
        {
            List<CorpoNovoRegistro> corposNovos =
                new List<CorpoNovoRegistro>();

            List<EstadoCorpoRegistro> estados =
                new List<EstadoCorpoRegistro>(universo.Corpos.Count);

            foreach (Corpo corpo in universo.Corpos)
            {
                if (!numerosDosCorpos.TryGetValue(corpo, out int numero))
                {
                    numero = proximoNumero++;

                    numerosDosCorpos.Add(corpo, numero);

                    corposNovos.Add(
                        new CorpoNovoRegistro(
                            numero,
                            corpo.Nome,
                            corpo.Massa,
                            corpo.Densidade
                        )
                    );
                }

                estados.Add(
                    new EstadoCorpoRegistro(
                        numero,
                        corpo.PosX,
                        corpo.PosY,
                        corpo.VelX,
                        corpo.VelY
                    )
                );
            }

            var momento =
                CalculosFisicos.CalcularQuantidadeMovimentoTotal(
                    universo.Corpos
                );

            var centroMassa =
                CalculosFisicos.CalcularCentroDeMassaTotal(
                    universo.Corpos
                );

            double energia =
                CalculosFisicos.CalcularEnergiaMecanicaTotal(
                    universo.Corpos
                );

            return new IteracaoRegistro(
                numeroIteracao,
                estados.Count,
                universo.QuantidadeFusoes,
                momento.X,
                momento.Y,
                centroMassa.X,
                centroMassa.Y,
                energia,
                corposNovos,
                estados
            );
        }
    }
}
