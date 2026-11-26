namespace HologramaGravitacional.Persistencia
{
    // Estados possíveis de uma sessão gravada no banco.
    public static class StatusSessao
    {
        public const string EmAndamento = "Em andamento";
        public const string Finalizada = "Finalizada";
        public const string Interrompida = "Interrompida";
    }

    // Dados necessários para abrir uma nova sessão.
    public sealed record NovaSessao(
        int QuantidadeCorpos,
        int QuantidadeIteracoes,
        double TempoFisicoPorIteracao,
        double IntervaloVisual,
        bool GerarCorposAleatoriamente,
        bool IniciarComVelocidadeZero);

    // =====================================================================
    // ALTERADO (N2 - BD II): modelo normalizado.
    //
    // Antes, CorpoRegistro guardava nome, massa, densidade, posição e
    // velocidade, e era gravado inteiro a CADA iteração. Mas nome, massa e
    // densidade nunca mudam durante a vida de um corpo (só a posição e a
    // velocidade mudam), então repeti-los a cada iteração é redundância
    // (viola a 2ª/3ª forma normal). O nome de um corpo resultante de
    // fusões é a concatenação dos nomes dos corpos de origem e pode ter
    // milhares de caracteres, o que tornava a repetição ainda mais cara.
    //
    // Agora o registro foi dividido em dois, cada um com sua tabela:
    //   CorpoNovoRegistro   -> tabela corpos        (gravado uma vez)
    //   EstadoCorpoRegistro -> tabela estados_corpo (gravado a cada iteração)
    // =====================================================================

    // Atributos fixos de um corpo. O número é sequencial dentro da sessão.
    public sealed record CorpoNovoRegistro(
        int Numero,
        string Nome,
        double Massa,
        double Densidade);

    // Posição e velocidade de um corpo em uma iteração.
    public sealed record EstadoCorpoRegistro(
        int CorpoNumero,
        double PosX,
        double PosY,
        double VelX,
        double VelY);

    // Fotografia do Universo em uma iteração, pronta para ser gravada.
    // A iteração 0 representa o estado inicial da sessão.
    //
    // ALTERADO (N2 - BD II): a lista única de corpos virou duas listas:
    // CorposNovos (corpos que aparecem pela primeira vez nesta iteração:
    // todos na iteração 0 e, depois, os criados por fusão) e Estados
    // (todos os corpos existentes nesta iteração).
    public sealed record IteracaoRegistro(
        int Numero,
        int QuantidadeCorpos,
        int QuantidadeFusoes,
        double MomentoX,
        double MomentoY,
        double CentroMassaX,
        double CentroMassaY,
        double EnergiaMecanica,
        IReadOnlyList<CorpoNovoRegistro> CorposNovos,
        IReadOnlyList<EstadoCorpoRegistro> Estados);

    // Linha da lista de sessões (consulta).
    public sealed record SessaoResumo(
        long Id,
        DateTime IniciadaEm,
        DateTime? FinalizadaEm,
        string Status,
        int QuantidadeCorposInicial,
        int IteracoesPlanejadas,
        double TempoFisicoPorIteracao,
        double IntervaloVisual,
        int IteracoesRegistradas)
    {
        public string Progresso =>
            $"{IteracoesRegistradas}/{IteracoesPlanejadas}";
    }

    // Linha da lista de iterações de uma sessão (consulta).
    //
    // ALTERADO (N2 - BD II): a coluna Id deu lugar a SessaoId. A tabela
    // iteracoes agora é identificada por (sessao_id, numero), sem chave
    // substituta.
    public sealed record IteracaoResumo(
        long SessaoId,
        int Numero,
        DateTime RegistradaEm,
        int QuantidadeCorpos,
        int QuantidadeFusoes,
        double MomentoX,
        double MomentoY,
        double CentroMassaX,
        double CentroMassaY,
        double EnergiaMecanica);

    // Linha da lista de corpos de uma iteração (consulta). Junta os
    // atributos fixos (corpos) com a posição e a velocidade na iteração
    // (estados_corpo).
    //
    // ALTERADO (N2 - BD II): substitui o uso de CorpoRegistro na consulta.
    public sealed record CorpoNaIteracao(
        int Numero,
        string Nome,
        double Massa,
        double Densidade,
        double PosX,
        double PosY,
        double VelX,
        double VelY);
}
