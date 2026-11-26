using System.Collections.Generic;

namespace HologramaGravitacional.Persistencia
{
    // ARQUIVO NOVO (Trabalho N2 - BD II).
    //
    // Consulta SELECT pronta para ser executada no banco. É usada pela
    // aba "Consultas rápidas" da tela de Histórico.
    //
    // UsaSessao: a consulta usa o parâmetro @sessao (sessão escolhida
    //            na lista de sessões).
    // UsaCorpo:  a consulta usa o parâmetro @corpo (número do corpo).
    public sealed record ConsultaPredefinida(
        string Titulo,
        string Descricao,
        string Sql,
        bool UsaSessao = false,
        bool UsaCorpo = false);

    // Catálogo de consultas. O texto SQL é o mesmo de banco/02_consultas.sql
    // (gerado a partir da mesma lista) e foi testado no MySQL 8.0.
    public static class ConsultasPredefinidas
    {
        public static IReadOnlyList<ConsultaPredefinida> Todas { get; } =
            new List<ConsultaPredefinida>
            {
                new ConsultaPredefinida(
                    "Volume do banco (linhas e tamanho por tabela)",
                    "Quantidade de linhas e espaço em disco de cada tabela. Os valores são estimativas do MySQL e podem atrasar até 24 horas.",
                    @"
                    SELECT table_name AS tabela,
                           table_rows AS linhas_estimadas,
                           ROUND(data_length / 1048576, 2) AS dados_mb,
                           ROUND(index_length / 1048576, 2) AS indices_mb,
                           ROUND((data_length + index_length) / 1048576, 2) AS total_mb
                    FROM information_schema.TABLES
                    WHERE table_schema = DATABASE() AND table_type = 'BASE TABLE'
                    ORDER BY (data_length + index_length) DESC
                    "),
                new ConsultaPredefinida(
                    "Sessões por status",
                    "Quantas sessões existem em cada status (Em andamento, Finalizada, Interrompida).",
                    @"
                    SELECT status,
                           COUNT(*) AS sessoes,
                           MIN(iniciada_em) AS primeira_sessao,
                           MAX(iniciada_em) AS ultima_sessao,
                           ROUND(AVG(quantidade_corpos_inicial), 1) AS media_corpos_iniciais
                    FROM sessoes
                    GROUP BY status
                    ORDER BY sessoes DESC
                    "),
                new ConsultaPredefinida(
                    "Simulações por dia (últimos 30 dias)",
                    "Quantidade de simulações executadas em cada dia. A média esperada é de 50 por dia.",
                    @"
                    SELECT DATE(iniciada_em) AS dia,
                           COUNT(*) AS simulacoes,
                           SUM(quantidade_corpos_inicial) AS corpos_iniciais_total,
                           MAX(quantidade_corpos_inicial) AS maior_simulacao
                    FROM sessoes
                    WHERE iniciada_em >= CURDATE() - INTERVAL 30 DAY
                    GROUP BY DATE(iniciada_em)
                    ORDER BY dia DESC
                    "),
                new ConsultaPredefinida(
                    "Sessões não finalizadas",
                    "Sessões Em andamento ou Interrompidas, com a quantidade de iterações que chegaram a ser gravadas.",
                    @"
                    SELECT s.id AS sessao,
                           s.iniciada_em,
                           s.finalizada_em,
                           s.status,
                           s.quantidade_corpos_inicial AS corpos,
                           s.iteracoes_planejadas,
                           (SELECT COUNT(*) FROM iteracoes i
                             WHERE i.sessao_id = s.id AND i.numero > 0) AS iteracoes_gravadas
                    FROM sessoes s
                    WHERE s.status IN ('Em andamento', 'Interrompida')
                    ORDER BY s.iniciada_em DESC
                    LIMIT 100
                    "),
                new ConsultaPredefinida(
                    "Sessões com mais fusões (10 primeiras)",
                    "Compara a quantidade de corpos no início e no fim da sessão e mostra quantas fusões ocorreram.",
                    @"
                    SELECT s.id AS sessao,
                           s.iniciada_em,
                           s.quantidade_corpos_inicial AS corpos_iniciais,
                           u.quantidade_corpos AS corpos_finais,
                           u.quantidade_fusoes AS fusoes
                    FROM sessoes s
                    JOIN iteracoes u
                      ON u.sessao_id = s.id
                     AND u.numero = (SELECT MAX(numero) FROM iteracoes WHERE sessao_id = s.id)
                    ORDER BY u.quantidade_fusoes DESC, s.id DESC
                    LIMIT 10
                    "),
                new ConsultaPredefinida(
                    "Energia mecânica: início x fim de cada sessão",
                    "Energia mecânica total na iteração 0 e na última iteração gravada. As fusões são inelásticas, então a energia varia.",
                    @"
                    SELECT s.id AS sessao,
                           i0.energia_mecanica AS energia_inicial,
                           iu.energia_mecanica AS energia_final,
                           ROUND((iu.energia_mecanica - i0.energia_mecanica)
                                 / NULLIF(ABS(i0.energia_mecanica), 0) * 100, 4) AS variacao_percentual,
                           iu.quantidade_fusoes AS fusoes
                    FROM sessoes s
                    JOIN iteracoes i0
                      ON i0.sessao_id = s.id AND i0.numero = 0
                    JOIN iteracoes iu
                      ON iu.sessao_id = s.id
                     AND iu.numero = (SELECT MAX(numero) FROM iteracoes WHERE sessao_id = s.id)
                    ORDER BY s.id DESC
                    LIMIT 50
                    "),
                new ConsultaPredefinida(
                    "Sessões candidatas à exclusão (mais de 1 mês)",
                    "Sessões que a próxima execução da limpeza automática vai remover.",
                    @"
                    SELECT id AS sessao,
                           iniciada_em,
                           status,
                           quantidade_corpos_inicial AS corpos,
                           TIMESTAMPDIFF(DAY, iniciada_em, NOW()) AS dias_de_idade
                    FROM sessoes
                    WHERE iniciada_em < NOW() - INTERVAL 1 MONTH
                    ORDER BY iniciada_em
                    LIMIT 200
                    "),
                new ConsultaPredefinida(
                    "Histórico da limpeza automática",
                    "Últimas execuções da stored procedure sp_purgar_dados_antigos e o que cada uma removeu.",
                    @"
                    SELECT id,
                           executada_em,
                           limite,
                           sessoes_removidas,
                           iteracoes_removidas,
                           corpos_removidos,
                           estados_removidos,
                           duracao_ms
                    FROM log_limpeza
                    ORDER BY id DESC
                    LIMIT 30
                    "),
                new ConsultaPredefinida(
                    "Agendamento da limpeza (evento do MySQL)",
                    "Mostra se o agendador de eventos está ligado e se o evento ev_purgar_dados_antigos existe e está ativo.",
                    @"
                    SELECT @@GLOBAL.event_scheduler AS agendador_de_eventos,
                           e.event_name AS evento,
                           e.status AS situacao,
                           e.last_executed AS ultima_execucao,
                           e.starts AS inicio_da_agenda,
                           CONCAT('a cada ', e.interval_value, ' ', e.interval_field) AS frequencia
                    FROM (SELECT 1 AS um) AS base
                    LEFT JOIN information_schema.EVENTS e
                      ON e.event_schema = DATABASE()
                     AND e.event_name = 'ev_purgar_dados_antigos'
                    "),
                new ConsultaPredefinida(
                    "Ciclo de vida dos corpos da sessão selecionada",
                    "Para cada corpo, a iteração em que apareceu e a última em que existiu. Corpos que somem antes do fim foram fundidos.",
                    @"
                    SELECT c.numero AS corpo,
                           LEFT(c.nome, 60) AS nome,
                           c.massa,
                           c.densidade,
                           MIN(e.iteracao_numero) AS apareceu_na_iteracao,
                           MAX(e.iteracao_numero) AS existiu_ate_a_iteracao
                    FROM corpos c
                    JOIN estados_corpo e
                      ON e.sessao_id = c.sessao_id AND e.corpo_numero = c.numero
                    WHERE c.sessao_id = @sessao
                    GROUP BY c.numero, c.nome, c.massa, c.densidade
                    ORDER BY c.numero
                    LIMIT 1000
                    ",
                    UsaSessao: true),
                new ConsultaPredefinida(
                    "Corpos mais rápidos na última iteração da sessão selecionada",
                    "Os 10 corpos de maior velocidade no último estado gravado da sessão.",
                    @"
                    SELECT c.numero AS corpo,
                           LEFT(c.nome, 60) AS nome,
                           c.massa,
                           e.pos_x,
                           e.pos_y,
                           SQRT(e.vel_x * e.vel_x + e.vel_y * e.vel_y) AS velocidade
                    FROM estados_corpo e
                    JOIN corpos c
                      ON c.sessao_id = e.sessao_id AND c.numero = e.corpo_numero
                    WHERE e.sessao_id = @sessao
                      AND e.iteracao_numero = (SELECT MAX(numero) FROM iteracoes WHERE sessao_id = @sessao)
                    ORDER BY velocidade DESC
                    LIMIT 10
                    ",
                    UsaSessao: true),
                new ConsultaPredefinida(
                    "Trajetória de um corpo na sessão selecionada",
                    "Posição e velocidade de um corpo em todas as iterações. Informe o número do corpo ao lado.",
                    @"
                    SELECT iteracao_numero AS iteracao,
                           pos_x,
                           pos_y,
                           vel_x,
                           vel_y
                    FROM estados_corpo
                    WHERE sessao_id = @sessao AND corpo_numero = @corpo
                    ORDER BY iteracao_numero
                    LIMIT 5000
                    ",
                    UsaSessao: true,
                    UsaCorpo: true)
            };
    }
}
