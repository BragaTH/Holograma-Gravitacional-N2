-- =====================================================================
-- MIGRAÇÃO DA VERSÃO ANTERIOR DO PROGRAMA
--
-- A versão anterior gravava o estado dos corpos em uma única tabela
-- (corpos_iteracao), com o nome, a massa e a densidade repetidos a cada
-- iteração. O esquema novo (01_criar_banco.sql) separa esses dados e usa
-- chaves diferentes nas tabelas sessoes e iteracoes. Por isso as
-- tabelas antigas não podem ser reaproveitadas.
--
-- ATENÇÃO: este script APAGA as sessões gravadas pela versão anterior.
-- Ele só age se a tabela corpos_iteracao (marca do esquema antigo)
-- existir; no esquema novo não faz nada.
--
-- Uso:  mysql -u root -p holograma_gravitacional < 00_remover_esquema_antigo.sql
-- =====================================================================

SET @antigo = (SELECT COUNT(*) FROM information_schema.TABLES
               WHERE table_schema = DATABASE() AND table_name = 'corpos_iteracao');

SET @comando = IF(@antigo > 0,
                  'DROP TABLE corpos_iteracao, iteracoes, sessoes',
                  'SELECT ''Esquema antigo não encontrado: nada foi removido.'' AS aviso');

PREPARE remover FROM @comando;
EXECUTE remover;
DEALLOCATE PREPARE remover;
