using System;
using System.IO;
using System.Text.Json;
using HologramaGravitacional.WPF.Models;

namespace HologramaGravitacional.WPF.Services
{
    public class PersistenciaConfiguracao
    {
        private readonly string caminhoArquivo;

        public PersistenciaConfiguracao()
        {
            caminhoArquivo = Path.Combine(
                AppContext.BaseDirectory,
                "configuracao_simulacao.json"
            );
        }

        public void Salvar(ConfiguracaoSimulacao configuracao)
        {
            string json = JsonSerializer.Serialize(
                configuracao,
                new JsonSerializerOptions
                {
                    WriteIndented = true
                }
            );

            File.WriteAllText(
                caminhoArquivo,
                json
            );
        }

        public ConfiguracaoSimulacao? Carregar()
        {
            if (!File.Exists(caminhoArquivo))
            {
                return null;
            }

            try
            {
                string json =
                    File.ReadAllText(caminhoArquivo);

                return JsonSerializer.Deserialize<ConfiguracaoSimulacao>(
                    json
                );
            }
            catch
            {
                return null;
            }
        }

        public bool Existe()
        {
            return File.Exists(caminhoArquivo);
        }
    }
}
