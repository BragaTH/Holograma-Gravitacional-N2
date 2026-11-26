-- =====================================================================
-- HOLOGRAMA GRAVITACIONAL - BANCO DE DADOS (MySQL 8.0+)
-- Trabalho N2 de Bancos de Dados II - modelo físico
--
-- Este arquivo é a FONTE ÚNICA do esquema:
--   * pode ser executado à mão (MySQL Workbench / linha de comando):
--       mysql -u root -p < 01_criar_banco.sql
--   * é embutido no programa (ver HologramaGravitacional.csproj) e
--     executado pelo RepositorioSessoes na primeira conexão.
--     O programa ignora os comandos CREATE DATABASE e USE (o banco já
--     vem definido em bancodados.json) e entende o comando DELIMITER.
--
-- Pode ser executado várias vezes: as tabelas e o evento só são criados
-- se ainda não existirem; a stored procedure é recriada.
--
-- Regra de escrita (o divisor de comandos do programa depende dela):
-- dentro de um comando comum, nenhuma linha de comentário pode terminar
-- com o delimitador atual.
-- =====================================================================

CREATE DATABASE IF NOT EXISTS holograma_gravitacional CHARACTER SET utf8mb4;

USE holograma_gravitacional;

-- ---------------------------------------------------------------------
-- SESSOES: uma linha por simulação executada (média de 50 por dia).
-- ---------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS sessoes (
    id                        INT UNSIGNED NOT NULL AUTO_INCREMENT,
    iniciada_em               DATETIME(3)  NOT NULL,
    finalizada_em             DATETIME(3)  NULL,
    status                    VARCHAR(20)  NOT NULL,
    quantidade_corpos_inicial INT          NOT NULL,
    iteracoes_planejadas      INT          NOT NULL,
    tempo_fisico_por_iteracao DOUBLE       NULL,
    intervalo_visual          DOUBLE       NULL,
    gerar_aleatoriamente      TINYINT(1)   NOT NULL,
    velocidade_inicial_zero   TINYINT(1)   NOT NULL,
    PRIMARY KEY (id),
    -- Limpeza: localizar sessões antigas (WHERE iniciada_em < limite).
    -- Consulta: simulações por dia e sessões de hoje.
    KEY idx_sessoes_iniciada_em (iniciada_em),
    -- Consulta: sessões de um status em um período.
    KEY idx_sessoes_status_iniciada (status, iniciada_em),
    CONSTRAINT ck_sessoes_status CHECK
        (status IN ('Em andamento', 'Finalizada', 'Interrompida'))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4
  COMMENT='Uma linha por simulação executada';

-- ---------------------------------------------------------------------
-- CORPOS: atributos que não mudam durante a vida de um corpo.
-- O número é sequencial dentro da sessão, na ordem em que o corpo
-- aparece (corpos iniciais primeiro, depois os criados por fusão).
-- ---------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS corpos (
    sessao_id  INT UNSIGNED NOT NULL,
    numero     INT UNSIGNED NOT NULL,
    nome       TEXT         NOT NULL,
    massa      DOUBLE       NULL,
    densidade  DOUBLE       NULL,
    PRIMARY KEY (sessao_id, numero),
    CONSTRAINT fk_corpos_sessao FOREIGN KEY (sessao_id)
        REFERENCES sessoes (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4
  COMMENT='Atributos fixos de cada corpo da sessão';

-- ---------------------------------------------------------------------
-- ITERACOES: métricas físicas do Universo em cada iteração.
-- A iteração 0 é o estado inicial da sessão.
-- ---------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS iteracoes (
    sessao_id         INT UNSIGNED NOT NULL,
    numero            INT UNSIGNED NOT NULL,
    registrada_em     DATETIME(3)  NOT NULL,
    quantidade_corpos INT          NOT NULL,
    quantidade_fusoes INT          NOT NULL,
    momento_x         DOUBLE       NULL,
    momento_y         DOUBLE       NULL,
    centro_massa_x    DOUBLE       NULL,
    centro_massa_y    DOUBLE       NULL,
    energia_mecanica  DOUBLE       NULL,
    PRIMARY KEY (sessao_id, numero),
    CONSTRAINT fk_iteracoes_sessao FOREIGN KEY (sessao_id)
        REFERENCES sessoes (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4
  COMMENT='Métricas do Universo em cada iteração';

-- ---------------------------------------------------------------------
-- ESTADOS_CORPO: posição e velocidade de cada corpo em cada iteração.
-- É a tabela de maior volume (até 400 linhas por iteração).
--
-- A chave primária (sessao_id, iteracao_numero, corpo_numero) deixa as
-- linhas de uma iteração juntas no disco: listar os corpos de uma
-- iteração lê um trecho contínuo da tabela.
--
-- O índice idx_estados_trajetoria atende a consulta "trajetória de um
-- corpo" e também é o índice que a chave estrangeira para CORPOS exige.
-- ---------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS estados_corpo (
    sessao_id       INT UNSIGNED NOT NULL,
    iteracao_numero INT UNSIGNED NOT NULL,
    corpo_numero    INT UNSIGNED NOT NULL,
    pos_x           DOUBLE       NULL,
    pos_y           DOUBLE       NULL,
    vel_x           DOUBLE       NULL,
    vel_y           DOUBLE       NULL,
    PRIMARY KEY (sessao_id, iteracao_numero, corpo_numero),
    KEY idx_estados_trajetoria (sessao_id, corpo_numero, iteracao_numero),
    CONSTRAINT fk_estados_iteracao FOREIGN KEY (sessao_id, iteracao_numero)
        REFERENCES iteracoes (sessao_id, numero) ON DELETE CASCADE,
    CONSTRAINT fk_estados_corpo FOREIGN KEY (sessao_id, corpo_numero)
        REFERENCES corpos (sessao_id, numero) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4
  COMMENT='Posição e velocidade de cada corpo em cada iteração';

-- ---------------------------------------------------------------------
-- LOG_LIMPEZA: registro de cada execução da limpeza periódica.
-- ---------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS log_limpeza (
    id                  INT UNSIGNED NOT NULL AUTO_INCREMENT,
    executada_em        DATETIME(3)  NOT NULL,
    limite              DATETIME(3)  NOT NULL,
    sessoes_removidas   INT          NOT NULL,
    iteracoes_removidas BIGINT       NOT NULL,
    corpos_removidos    BIGINT       NOT NULL,
    estados_removidos   BIGINT       NOT NULL,
    duracao_ms          BIGINT       NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4
  COMMENT='Histórico das execuções de sp_purgar_dados_antigos';

-- ---------------------------------------------------------------------
-- STORED PROCEDURE DE LIMPEZA
--
-- Remove as sessões iniciadas há mais de p_meses meses e tudo que
-- depende delas. Apaga em lotes de p_lote linhas (a tabela
-- estados_corpo chega a dezenas de milhões de linhas), então cada
-- DELETE é curto e não segura bloqueios por muito tempo.
--
-- Ordem de exclusão por sessão: estados -> iterações -> corpos -> sessão.
-- Como os estados já saíram, as exclusões em cascata das chaves
-- estrangeiras não têm trabalho pesado a fazer.
--
-- Uso manual:  CALL sp_purgar_dados_antigos(1, 10000);
-- ---------------------------------------------------------------------
DELIMITER $$

DROP PROCEDURE IF EXISTS sp_purgar_dados_antigos$$

CREATE PROCEDURE sp_purgar_dados_antigos(IN p_meses INT, IN p_lote INT)
BEGIN
    DECLARE v_limite    DATETIME(3);
    DECLARE v_inicio    DATETIME(3);
    DECLARE v_sessao    INT UNSIGNED;
    DECLARE v_linhas    INT DEFAULT 0;
    DECLARE v_sessoes   INT DEFAULT 0;
    DECLARE v_iteracoes BIGINT DEFAULT 0;
    DECLARE v_corpos    BIGINT DEFAULT 0;
    DECLARE v_estados   BIGINT DEFAULT 0;
    DECLARE v_trava     INT DEFAULT 0;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        DO RELEASE_LOCK('purga_holograma_gravitacional');
        RESIGNAL;
    END;

    IF p_meses IS NULL OR p_meses < 1 THEN
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = 'p_meses deve ser maior ou igual a 1';
    END IF;

    IF p_lote IS NULL OR p_lote < 100 THEN
        SET p_lote = 10000;
    END IF;

    -- Impede duas limpezas ao mesmo tempo (evento + chamada manual).
    SET v_trava = COALESCE(GET_LOCK('purga_holograma_gravitacional', 0), 0);

    IF v_trava = 0 THEN
        SELECT 'Já existe uma limpeza em execução.' AS mensagem;
    ELSE
        SET v_inicio = NOW(3);
        SET v_limite = NOW(3) - INTERVAL p_meses MONTH;

        SET v_sessao = (SELECT MIN(id) FROM sessoes WHERE iniciada_em < v_limite);

        WHILE v_sessao IS NOT NULL DO
            REPEAT
                DELETE FROM estados_corpo WHERE sessao_id = v_sessao LIMIT p_lote;
                SET v_linhas  = ROW_COUNT();
                SET v_estados = v_estados + v_linhas;
            UNTIL v_linhas < p_lote END REPEAT;

            DELETE FROM iteracoes WHERE sessao_id = v_sessao;
            SET v_iteracoes = v_iteracoes + ROW_COUNT();

            DELETE FROM corpos WHERE sessao_id = v_sessao;
            SET v_corpos = v_corpos + ROW_COUNT();

            DELETE FROM sessoes WHERE id = v_sessao;
            SET v_sessoes = v_sessoes + ROW_COUNT();

            SET v_sessao = (SELECT MIN(id) FROM sessoes WHERE iniciada_em < v_limite);
        END WHILE;

        INSERT INTO log_limpeza (
            executada_em, limite, sessoes_removidas, iteracoes_removidas,
            corpos_removidos, estados_removidos, duracao_ms)
        VALUES (
            v_inicio, v_limite, v_sessoes, v_iteracoes,
            v_corpos, v_estados,
            TIMESTAMPDIFF(MICROSECOND, v_inicio, NOW(3)) DIV 1000);

        DO RELEASE_LOCK('purga_holograma_gravitacional');

        SELECT v_limite    AS limite,
               v_sessoes   AS sessoes_removidas,
               v_iteracoes AS iteracoes_removidas,
               v_corpos    AS corpos_removidos,
               v_estados   AS estados_removidos;
    END IF;
END$$

-- ---------------------------------------------------------------------
-- EVENTO: executa a limpeza todos os dias às 03:00.
-- Exige o agendador de eventos ligado (padrão no MySQL 8):
--   SHOW VARIABLES LIKE 'event_scheduler';
--   SET GLOBAL event_scheduler = ON;
-- ---------------------------------------------------------------------
CREATE EVENT IF NOT EXISTS ev_purgar_dados_antigos
    ON SCHEDULE EVERY 1 DAY
    STARTS (TIMESTAMP(CURRENT_DATE) + INTERVAL 1 DAY + INTERVAL 3 HOUR)
    ON COMPLETION PRESERVE
    ENABLE
    COMMENT 'Remove sessões com mais de 1 mês'
DO CALL sp_purgar_dados_antigos(1, 10000)$$

DELIMITER ;
