# Trabalho N2 – Bancos de Dados II
## Banco de dados do Holograma Gravitacional (MySQL 8.0)

Este documento acompanha os scripts da pasta `banco/` e descreve os cinco artefatos pedidos: modelo relacional, modelo lógico, modelo físico, estudo de volumetria e criação do banco no MySQL.

| Arquivo | Conteúdo |
|---|---|
| `01_criar_banco.sql` | **Criação do banco**: tabelas, índices, chaves, stored procedure de limpeza e evento agendado |
| `02_consultas.sql` | 12 SELECTs prontos (os mesmos da aba *Consultas rápidas* do programa) |
| `03_popular_dados_teste.sql` | Gerador opcional de dados fictícios (usado nas medições deste documento) |
| `00_remover_esquema_antigo.sql` | Migração: apaga o esquema da versão anterior do programa |

---

## 1. Premissas do enunciado

- Em média **50 simulações por dia**, sempre com **até 400 corpos**.
- Dados com mais de **1 mês** devem ser excluídos periodicamente por **stored procedure**.
- Índices para otimizar as consultas.

Premissa adicional (não consta no enunciado): o número de iterações por simulação. O programa propõe **1000** por padrão; este estudo usa esse valor e mostra a sensibilidade para outros (seção 6.4).

---

## 2. Modelo lógico (entidades, atributos e relacionamentos)

```mermaid
erDiagram
    SESSOES ||--o{ CORPOS : "possui"
    SESSOES ||--o{ ITERACOES : "registra"
    ITERACOES ||--o{ ESTADOS_CORPO : "contem"
    CORPOS ||--o{ ESTADOS_CORPO : "e descrito por"

    SESSOES {
        int id PK
        datetime iniciada_em
        datetime finalizada_em
        string status
        int quantidade_corpos_inicial
        int iteracoes_planejadas
        double tempo_fisico_por_iteracao
        double intervalo_visual
        bool gerar_aleatoriamente
        bool velocidade_inicial_zero
    }
    CORPOS {
        int sessao_id PK,FK
        int numero PK
        text nome
        double massa
        double densidade
    }
    ITERACOES {
        int sessao_id PK,FK
        int numero PK
        datetime registrada_em
        int quantidade_corpos
        int quantidade_fusoes
        double momento_x
        double momento_y
        double centro_massa_x
        double centro_massa_y
        double energia_mecanica
    }
    ESTADOS_CORPO {
        int sessao_id PK,FK
        int iteracao_numero PK,FK
        int corpo_numero PK,FK
        double pos_x
        double pos_y
        double vel_x
        double vel_y
    }
    LOG_LIMPEZA {
        int id PK
        datetime executada_em
        datetime limite
        int sessoes_removidas
        bigint iteracoes_removidas
        bigint corpos_removidos
        bigint estados_removidos
        bigint duracao_ms
    }
```

**Cardinalidades.** Uma sessão tem até 799 corpos distintos (400 iniciais mais até 399 criados por fusão) e várias iterações. Uma iteração contém um estado para cada corpo existente naquele momento. Um corpo tem um estado por iteração em que existiu. `LOG_LIMPEZA` é independente: guarda a auditoria da limpeza.

### Decisão de projeto: separar `corpos` de `estados_corpo`

A versão anterior do programa gravava uma única tabela (`corpos_iteracao`) com nome, massa, densidade, posição e velocidade de cada corpo **a cada iteração**. Mas nome, massa e densidade **nunca mudam** durante a vida de um corpo (no código, `Corpo` só altera posição e velocidade). Guardá-los em toda iteração é redundância e fere a 2ª/3ª forma normal (atributos que dependem só do corpo, e não do par corpo + iteração).

Além disso, o nome de um corpo criado por fusão é a concatenação dos nomes dos corpos de origem (`Corpo-1-Corpo-2-...`) e pode chegar a milhares de caracteres.

### Normalização

- **1FN**: todos os atributos são atômicos; nenhum campo guarda listas.
- **2FN**: em `estados_corpo` (chave composta de 3 colunas), `pos_x`, `pos_y`, `vel_x`, `vel_y` dependem da chave inteira. Nome, massa e densidade, que dependem só de `(sessao_id, corpo_numero)`, foram para `corpos`.
- **3FN**: não há dependência entre atributos não-chave. Em `iteracoes`, as métricas (momento, centro de massa, energia) dependem só de `(sessao_id, numero)`.

---

## 3. Modelo relacional

Chaves primárias em **negrito**; chaves estrangeiras indicadas com `→`.

```
SESSOES       (**id**, iniciada_em, finalizada_em, status, quantidade_corpos_inicial,
               iteracoes_planejadas, tempo_fisico_por_iteracao, intervalo_visual,
               gerar_aleatoriamente, velocidade_inicial_zero)

CORPOS        (**sessao_id**, **numero**, nome, massa, densidade)
               sessao_id → SESSOES.id

ITERACOES     (**sessao_id**, **numero**, registrada_em, quantidade_corpos,
               quantidade_fusoes, momento_x, momento_y, centro_massa_x,
               centro_massa_y, energia_mecanica)
               sessao_id → SESSOES.id

ESTADOS_CORPO (**sessao_id**, **iteracao_numero**, **corpo_numero**,
               pos_x, pos_y, vel_x, vel_y)
               (sessao_id, iteracao_numero) → ITERACOES (sessao_id, numero)
               (sessao_id, corpo_numero)    → CORPOS    (sessao_id, numero)

LOG_LIMPEZA   (**id**, executada_em, limite, sessoes_removidas, iteracoes_removidas,
               corpos_removidos, estados_removidos, duracao_ms)
```

Escolha de chaves: `iteracoes` e `corpos` usam **chave natural composta** (sessão + número) em vez de um `id` substituto. Isso evita uma coluna e um índice a mais e, principalmente, faz a chave primária de `estados_corpo` (a maior tabela) ter só 12 bytes e manter juntas, no disco, as linhas de uma mesma iteração.

Todas as chaves estrangeiras usam `ON DELETE CASCADE`.

---

## 4. Modelo físico

O modelo físico completo, executável, está em **`01_criar_banco.sql`** (MySQL 8.0, InnoDB, `utf8mb4`).

### 4.1 Dicionário resumido

| Tabela | Chave primária | Tipos relevantes | Papel |
|---|---|---|---|
| `sessoes` | `id` INT UNSIGNED AUTO_INCREMENT | `DATETIME(3)`, `VARCHAR(20)` com `CHECK` (3 status válidos) | 1 linha por simulação |
| `corpos` | `(sessao_id, numero)` | `TEXT` (nome pode ser longo), `DOUBLE` | atributos fixos do corpo |
| `iteracoes` | `(sessao_id, numero)` | `DOUBLE` | métricas por iteração |
| `estados_corpo` | `(sessao_id, iteracao_numero, corpo_numero)` | 3 × `INT UNSIGNED` + 4 × `DOUBLE` | **tabela de maior volume** |
| `log_limpeza` | `id` | `BIGINT` para contadores | auditoria da limpeza |

Detalhes de projeto:

- `DOUBLE` para grandezas físicas (as massas chegam a 10¹² kg e a energia a 10¹⁵ J). `NaN` e infinito, que o MySQL não armazena, são gravados como `NULL` pelo programa.
- `DATETIME(3)`: milissegundos, para ordenar eventos de uma mesma sessão.
- `INT UNSIGNED` em `sessao_id`: 4 bytes bastam (4 bilhões de sessões) e cada byte economizado em `estados_corpo` é multiplicado por centenas de milhões de linhas.

### 4.2 Índices

| Índice | Tabela | Consulta que atende | Evidência (MySQL 8.0.46, 800 mil linhas) |
|---|---|---|---|
| `PRIMARY (sessao_id, iteracao_numero, corpo_numero)` | `estados_corpo` | corpos de uma iteração (tela de Histórico) | `EXPLAIN`: `type=ref`, 400 linhas lidas; **0,65 ms** |
| `idx_estados_trajetoria (sessao_id, corpo_numero, iteracao_numero)` | `estados_corpo` | trajetória de um corpo; ciclo de vida dos corpos; também exigido pela FK para `corpos` | com o índice: 1.001 linhas lidas, **7,7 ms**. Sem ele (`IGNORE INDEX`): 419.118 linhas lidas, **103 ms** (13× mais lento) |
| `PRIMARY (sessao_id, numero)` | `iteracoes` | iterações de uma sessão, contagem por sessão | leitura de faixa contínua |
| `PRIMARY (sessao_id, numero)` | `corpos` | atributos dos corpos de uma sessão | idem |
| `idx_sessoes_iniciada_em (iniciada_em)` | `sessoes` | **limpeza** (`WHERE iniciada_em < limite`), simulações por dia | `EXPLAIN`: `type=range`, `Using index` |
| `idx_sessoes_status_iniciada (status, iniciada_em)` | `sessoes` | sessões por status em um período | tabela pequena (~1.500 linhas) |

> **Custo do índice de trajetória.** Ele ocupa ~47 bytes por linha de `estados_corpo`, cerca de 40% do total (ver 6.2). Foi mantido porque o MySQL exigiria um índice equivalente para a chave estrangeira `fk_estados_corpo` de qualquer forma, e porque acelera 13× a consulta de trajetória. Se o espaço em disco for mais importante que a integridade referencial entre `estados_corpo` e `corpos`, é possível remover a chave estrangeira e o índice, economizando ~27 GiB no cenário base.

---

## 5. Limpeza de dados antigos (stored procedure + evento)

**`sp_purgar_dados_antigos(p_meses, p_lote)`** remove as sessões iniciadas há mais de `p_meses` meses e tudo que depende delas.

- **Em lotes** de `p_lote` linhas (padrão 10.000): a tabela `estados_corpo` chega a centenas de milhões de linhas, e um único `DELETE` gigante seguraria bloqueios e inflaria o *undo log*.
- **Ordem**: `estados_corpo` → `iteracoes` → `corpos` → `sessoes`, sessão por sessão. Como os estados já saíram, o `ON DELETE CASCADE` não tem trabalho pesado.
- **Trava** (`GET_LOCK`) impede duas limpezas simultâneas (evento + chamada manual).
- Valida o parâmetro (`SIGNAL SQLSTATE '45000'`) e libera a trava em caso de erro.
- Grava uma linha em `log_limpeza` a cada execução.

**`ev_purgar_dados_antigos`** (evento do MySQL) chama a procedure **todos os dias às 03:00**. Exige `event_scheduler = ON`, que é o padrão do MySQL 8.

### Testes realizados

| Teste | Resultado |
|---|---|
| Sessões de 40, 40 e 31 dias, mais uma de 29 dias e uma de hoje | removeu as 3 antigas (incluindo a de 31 dias); **preservou** a de 29 dias e a de hoje |
| Limpeza de 821.200 linhas de estados | 19,5 s (~42 mil linhas/s) |
| Segunda chamada sem nada a remover | retorna zeros, não falha |
| `CALL sp_purgar_dados_antigos(0, 10000)` | erro 45000 "p_meses deve ser maior ou igual a 1" |
| Outra conexão segurando a trava | retorna "Já existe uma limpeza em execução" |
| Evento agendado para disparar em 3 s | executou sozinho e registrou em `log_limpeza` |

Uso manual: `CALL sp_purgar_dados_antigos(1, 10000);`

---

## 6. Estudo de volumetria

### 6.1 Método

Os tamanhos **não são estimativas teóricas**: foram medidos. Gerou-se 800.800 linhas em `estados_corpo` (2 sessões × 400 corpos × 1001 iterações, com `03_popular_dados_teste.sql`, uma transação por iteração como o programa faz) e leu-se o tamanho real em `information_schema.TABLES` (MySQL 8.0.46, InnoDB, páginas de 16 KB). O resultado foi extrapolado para o volume esperado.

### 6.2 Tamanho medido por linha

| Tabela | Dados | Índices | **Total por linha** |
|---|---|---|---|
| `estados_corpo` | 68,9 B | 46,6 B | **115,5 B** |
| `iteracoes` | ~105 B | (na PK) | ~105 B |
| `corpos` | ~105 B | (na PK) | ~105 B |

A linha de `estados_corpo` tem 44 bytes de dados úteis (3 × 4 de chave + 4 × 8 de `DOUBLE`) e o restante é sobrecarga do InnoDB (cabeçalho, ID de transação, ponteiro de *rollback*, páginas não totalmente cheias).

O índice secundário custa mais que o "ideal" porque suas entradas são inseridas fora de ordem (intercaladas por corpo), o que deixa as páginas ~50% cheias.

### 6.3 Volume esperado (cenário base)

Premissas: 50 sessões/dia × 400 corpos × 1001 iterações (0 a 1000). É o **pior caso**: as fusões reduzem o número de corpos ao longo da sessão.

| Grandeza | Por dia | Janela de 31 dias* |
|---|---|---|
| Linhas de `estados_corpo` | 20,02 milhões | **620,6 milhões** |
| Linhas de `iteracoes` | 50.050 | 1,55 milhão |
| Linhas de `corpos` (máx.) | 39.950 | 1,24 milhão |
| Linhas de `sessoes` | 50 | 1.550 |
| **Tamanho em disco (dados + índices)** | ~2,2 GiB | **~67 GiB** |

\* A limpeza roda uma vez por dia, então no instante anterior a ela existem até 31 dias de dados (30 dias de retenção + 1 dia de espera).

**Observação.** O MySQL não devolve ao sistema operacional o espaço liberado pela limpeza; o arquivo `.ibd` permanece com o tamanho do pico e as páginas liberadas são reaproveitadas pelas novas gravações. Portanto o arquivo estabiliza em torno de 67 GiB.

### 6.4 Sensibilidade ao número de iterações e de corpos

| Cenário | Linhas/dia (estados) | Janela de 31 dias | Disco |
|---|---|---|---|
| 400 corpos × **500** iterações | 10,0 M | 310,6 M | 33,6 GiB |
| **400 × 1000 (base)** | 20,0 M | 620,6 M | **67,0 GiB** |
| 400 × 2000 | 40,0 M | 1.240,6 M | 133,8 GiB |
| 200 × 1000 | 10,0 M | 310,3 M | 33,6 GiB |
| base, **sem** o índice de trajetória | 20,0 M | 620,6 M | 39,8 GiB |

O volume é **linear** no produto corpos × iterações.

### 6.5 Desempenho de gravação e de limpeza (medido)

| Item | Medido | Necessário | Conclusão |
|---|---|---|---|
| Inserção em `estados_corpo` | ~67 mil linhas/s | pico de 8.000 linhas/s por simulação (20 iterações/s × 400 corpos); média de 232 linhas/s | folga de ~8× no pico |
| Limpeza diária | ~42 mil linhas/s | 20 milhões de linhas/dia | **~8 minutos** por execução, às 03:00 |

Medições feitas num contêiner Linux, com um cliente; um servidor real pode variar, mas a ordem de grandeza tem margem.

### 6.6 Recomendações

1. **Disco**: reservar pelo menos **100 GB** para o cenário base (67 GiB de dados + folga para *undo*, tabelas temporárias e crescimento).
2. **Log binário**: medido em ~46 bytes por linha, tanto para inserção quanto para exclusão, ou seja ~1,8 GB/dia (~55 GB em 30 dias, que é o padrão de retenção do MySQL 8, `binlog_expire_logs_seconds = 2592000`). Se não houver replicação, desligar (`skip-log-bin`) ou reduzir a retenção para poucos dias.
3. **Memória**: `innodb_buffer_pool_size` que comporte ao menos os dados de algumas sessões recentes (as consultas do histórico leem sessões inteiras de ~400 mil linhas).
4. **Alternativa para volumes maiores**: particionar `estados_corpo` por data e trocar o `DELETE` em lotes por `DROP PARTITION` (instantâneo). O MySQL não permite chaves estrangeiras em tabelas particionadas, então seria preciso abrir mão das FKs dessa tabela.
5. **Alternativa para reduzir espaço**: gravar um estado a cada *n* iterações em vez de todas.

### 6.7 Comparação com o esquema anterior

Medido com os mesmos dados (≈800 mil linhas):

| Esquema | Dados | Índices | Por linha |
|---|---|---|---|
| Anterior (`corpos_iteracao`, 1 índice simples) | 77,6 MiB | 17,6 MiB | 125,3 B |
| Novo (`estados_corpo`, com índice de trajetória) | 52,6 MiB | 35,6 MiB | 115,9 B |
| Novo, **sem** índice de trajetória | 52,6 MiB | 0 | ~69 B |

Neste teste os nomes são curtos (`Corpo-12`), por isso o ganho com o índice é de apenas ~7%. A economia real é maior quando há fusões, pois o esquema anterior repetia em cada iteração o nome composto (de dezenas até milhares de caracteres). O novo esquema também oferece integridade referencial e consulta de trajetória indexada, que o anterior não tinha.

---

## 7. Como criar e testar o banco

```bash
# 1. Criar o banco (uma vez; o programa também faz isso sozinho ao conectar)
mysql -u root -p < banco/01_criar_banco.sql

# 2. (Opcional) Gerar dados de teste: 2 sessões de hoje e 3 de 40 dias atrás
mysql -u root -p holograma_gravitacional -e "
  CALL sp_teste_popular(2, 400, 1000, 0);
  CALL sp_teste_popular(3, 400, 100, 40);"

# 3. Executar a limpeza e ver o resultado
mysql -u root -p holograma_gravitacional -e "
  CALL sp_purgar_dados_antigos(1, 10000);
  SELECT * FROM log_limpeza;"
```

Para quem já rodou a versão anterior do programa, o banco existente tem o esquema antigo e o programa exibe um aviso. Execute `00_remover_esquema_antigo.sql` (apaga as sessões antigas) ou use outro nome de banco em `bancodados.json`.

---

## 8. Alterações no programa (Holograma Gravitacional)

Todas as alterações estão comentadas no código com o marcador **`ALTERADO (N2 - BD II)`** ou **`NOVO (N2 - BD II)`**.

| Arquivo | Alteração |
|---|---|
| `HologramaGravitacional.csproj` | embute `banco/01_criar_banco.sql` como recurso |
| `Persistencia/RepositorioSessoes.cs` | executa o script embutido; grava no modelo normalizado; consultas ajustadas; novo `ExecutarConsultaAsync`; detecta esquema antigo |
| `Persistencia/RegistrosPersistencia.cs` | registros divididos em `CorpoNovoRegistro` / `EstadoCorpoRegistro`; `IteracaoResumo.Id` → `SessaoId`; novo `CorpoNaIteracao` |
| `Persistencia/CapturaUniverso.cs` | deixou de ser estática (numera os corpos e lembra quais já foram gravados) |
| `Persistencia/ConsultasPredefinidas.cs` | **novo**: os 12 SELECTs prontos |
| `Views/SimulacaoView.xaml.cs` | usa uma instância de `CapturaUniverso` |
| `Views/HistoricoView.xaml` e `.xaml.cs` | abas *Sessões e iterações* e **Consultas rápidas**; coluna do nº do corpo |
| `Views/ConfiguracaoView.xaml` e `.xaml.cs` | **botões Histórico e Teste de Desempenho na tela inicial** |
