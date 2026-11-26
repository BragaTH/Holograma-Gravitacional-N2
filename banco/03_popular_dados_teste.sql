-- =====================================================================
-- GERADOR DE DADOS DE TESTE (opcional)
--
-- Cria sessões fictícias para medir volumetria, testar os índices e
-- testar a limpeza. NÃO faz parte do esquema e NÃO é executado pelo
-- programa. Execute depois de 01_criar_banco.sql, no banco do projeto.
--
--   CALL sp_teste_popular(sessoes, corpos, iteracoes, dias_atras);
--
-- Exemplos:
--   CALL sp_teste_popular(2, 400, 1000, 0);   -- 2 sessões de hoje
--   CALL sp_teste_popular(3, 400, 100, 40);   -- 3 sessões de 40 dias atrás
--                                             -- (serão apagadas pela limpeza)
-- Para apagar tudo o que foi gerado:  DELETE FROM sessoes;
-- (a exclusão em cascata remove iterações, corpos e estados)
--
-- Cada iteração é gravada em uma transação própria, como o programa faz.
-- =====================================================================
DELIMITER $$

DROP PROCEDURE IF EXISTS sp_teste_popular$$

CREATE PROCEDURE sp_teste_popular(
    IN p_sessoes INT, IN p_corpos INT, IN p_iteracoes INT, IN p_dias_atras INT)
BEGIN
    DECLARE v_s INT DEFAULT 0;
    DECLARE v_i INT;
    DECLARE v_id INT UNSIGNED;
    DECLARE v_inicio DATETIME(3);

    SET SESSION cte_max_recursion_depth = 100000;

    WHILE v_s < p_sessoes DO
        SET v_inicio = NOW(3) - INTERVAL p_dias_atras DAY - INTERVAL v_s MINUTE;

        INSERT INTO sessoes (
            iniciada_em, finalizada_em, status, quantidade_corpos_inicial,
            iteracoes_planejadas, tempo_fisico_por_iteracao, intervalo_visual,
            gerar_aleatoriamente, velocidade_inicial_zero)
        VALUES (
            v_inicio, v_inicio + INTERVAL 1 MINUTE, 'Finalizada', p_corpos,
            p_iteracoes, 1, 0.05, 1, 0);

        SET v_id = LAST_INSERT_ID();

        INSERT INTO corpos (sessao_id, numero, nome, massa, densidade)
        WITH RECURSIVE seq (n) AS (
            SELECT 1 UNION ALL SELECT n + 1 FROM seq WHERE n < p_corpos)
        SELECT v_id, n, CONCAT('Corpo-', n),
               1e12 + RAND() * 9e12, 0.0899 + RAND() * 22589
        FROM seq;

        SET v_i = 0;
        WHILE v_i <= p_iteracoes DO
            START TRANSACTION;

            INSERT INTO iteracoes (
                sessao_id, numero, registrada_em, quantidade_corpos,
                quantidade_fusoes, momento_x, momento_y, centro_massa_x,
                centro_massa_y, energia_mecanica)
            VALUES (
                v_id, v_i, v_inicio + INTERVAL v_i SECOND, p_corpos, 0,
                RAND(), RAND(), RAND() * 1000, RAND() * 1000, -RAND() * 1e15);

            INSERT INTO estados_corpo (
                sessao_id, iteracao_numero, corpo_numero,
                pos_x, pos_y, vel_x, vel_y)
            SELECT v_id, v_i, numero,
                   RAND() * 20000 - 10000, RAND() * 20000 - 10000,
                   RAND() * 2 - 1, RAND() * 2 - 1
            FROM corpos
            WHERE sessao_id = v_id;

            COMMIT;

            SET v_i = v_i + 1;
        END WHILE;

        SET v_s = v_s + 1;
    END WHILE;
END$$

DELIMITER ;
