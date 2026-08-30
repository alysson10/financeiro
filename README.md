# FinanceiroApi2

API de gestão financeira com processamento assíncrono de lançamentos por meio do padrão **Transactional Outbox**, consolidação diária de créditos e débitos e execução do processamento em background com **Hangfire**.

## 1. Visão geral

A aplicação permite registrar lançamentos financeiros dos tipos `CREDIT` e `DEBIT`.

Cada lançamento possui valor, tipo, descrição, identificador, data de criação e estado de consolidação.

Ao criar um lançamento, a aplicação persiste:
1. uma `Transaction`;
2. um `OutboxMessage` contendo um `TransactionCreatedEvent`.

As duas alterações são persistidas pelo mesmo `DbContext` através de um único `SaveChangesAsync`.

Posteriormente, o Hangfire processa as mensagens pendentes do Outbox. O evento é consumido e a transação é consolidada em `DailyBalances`.

O consolidado diário mantém:
- total de créditos;
- total de débitos;
- quantidade de transações;
- saldo calculado como `TotalCredit - TotalDebit`.

---

## 2. Objetivos técnicos

A solução busca demonstrar:
- separação de responsabilidades;
- regras de domínio;
- CQRS/MediatR;
- FluentValidation;
- Repository Pattern;
- Transactional Outbox;
- processamento assíncrono;
- idempotência;
- controle de concorrência;
- transações SQL;
- Entity Framework Core;
- SQL Server;
- retry/resiliência;
- testes unitários;
- testes de integração.

A arquitetura é deliberadamente pragmática: as abstrações devem existir quando agregam valor, sem introduzir complexidade desnecessária.

---

## 3. Arquitetura

```text
HTTP
 │
 ▼
Endpoint
 │
 ▼
MediatR
 │
 ▼
CreateEntryCommand
 │
 ▼
CreateEntryCommandHandler
 │
 ├───────────────┐
 ▼               ▼
Transaction    OutboxMessage
 │               │
 └───────┬───────┘
         ▼
   SaveChangesAsync
         │
         ▼
     SQL Server

         ...

Hangfire
   │
   ▼
ConsolidationJob
   │
   ▼
OutboxMessage
   │
   ▼
Transaction
   │
   ▼
DailyBalance
```

---

## 4. Organização por responsabilidade

### Domain

Contém entidades, enums, eventos e regras de negócio fundamentais.

Principais elementos:
- `Transaction`
- `DailyBalance`
- `OutboxMessage`
- `EntryType`
- `TransactionCreatedEvent`

### Application

Contém:
- Commands;
- Handlers;
- Validators;
- Responses;
- interfaces necessárias à aplicação.

### Infrastructure

Contém:
- Entity Framework Core;
- SQL Server;
- repositórios;
- background jobs;
- persistência;
- processamento do Outbox.

### WebApi

Responsável pela exposição HTTP e composição da aplicação.

---

## 5. Criação de lançamento

Endpoint:

```http
POST /api/v1/entries
```

Exemplo:

```json
{
  "amount": 100.00,
  "type": "Credit",
  "description": "Venda"
}
```

O `CreateEntryCommandHandler`:

1. valida o comando;
2. cria `Transaction`;
3. adiciona a transação ao repositório;
4. cria `TransactionCreatedEvent`;
5. serializa o evento;
6. cria `OutboxMessage`;
7. adiciona a mensagem ao repositório;
8. executa um único `SaveChangesAsync`;
9. retorna o identificador e a data da transação.

---

## 6. Validação

O `CreateEntryCommandValidator` valida:
- `Amount` maior que zero;
- `Type` pertencente ao enum válido.

A validação ocorre antes da criação da entidade e do Outbox.

---

## 7. Transactional Outbox

O padrão Outbox evita que a aplicação tenha uma `Transaction` persistida sem seu respectivo evento.

O fluxo é:

```text
Transaction
     +
OutboxMessage
     │
     ▼
SaveChangesAsync
     │
     ▼
SQL Server
```

A mensagem contém:
- `Type`;
- `Payload`;
- `CreatedAt`;
- `ProcessedAt`.

O payload contém os dados do `TransactionCreatedEvent`.

---

## 8. Processamento do Outbox

O Hangfire agenda o job recorrente:

```text
process-outbox
```

com execução a cada minuto.

O job busca mensagens com:

```text
ProcessedAt IS NULL
```

Para cada mensagem:

1. valida a mensagem;
2. desserializa o evento;
3. localiza a `Transaction`;
4. verifica se ela já foi consolidada;
5. localiza ou cria o `DailyBalance`;
6. aplica crédito ou débito;
7. marca a `Transaction` como consolidada;
8. marca o `OutboxMessage` como processado;
9. persiste;
10. confirma a transação.

---

## 9. Idempotência

A consolidação utiliza `Transaction.ConsolidatedAt` como indicador de estado.

Antes de alterar o saldo, o processamento verifica:

```text
ConsolidatedAt != NULL
```

Se a transação já estiver consolidada, ela não é aplicada novamente.

O Outbox possui também `ProcessedAt`, que identifica mensagens já processadas.

O objetivo é permitir redelivery/retry sem gerar uma segunda movimentação financeira para a mesma transação.

---

## 10. Concorrência

A consolidação utiliza SQL Server com transação `Serializable` e consultas que utilizam:

```sql
UPDLOCK
HOLDLOCK
ROWLOCK
```

O objetivo é proteger a atualização de um mesmo `DailyBalance` quando existem operações concorrentes.

Fluxo:

```text
BEGIN TRANSACTION
       │
       ▼
Lock DailyBalance
       │
       ▼
Atualiza saldo
       │
       ▼
Marca Transaction
       │
       ▼
Marca Outbox
       │
       ▼
SaveChanges
       │
       ▼
COMMIT
```

---

## 11. Resiliência

O SQL Server utiliza `EnableRetryOnFailure`.

Quando existe uma transação manual, a operação é executada através da `ExecutionStrategy` do EF Core para que toda a unidade transacional possa ser repetida de forma coerente.

O Hangfire também possui retry configurado para o job.

---

## 12. DailyBalance

`DailyBalance` representa o consolidado financeiro de uma data.

Propriedades principais:

```text
Date
TotalCredit
TotalDebit
Balance
TransactionCount
```

A regra:

```text
Balance = TotalCredit - TotalDebit
```

As operações de domínio são:

```text
AddCredit(amount)
AddDebit(amount)
```

Ambas incrementam `TransactionCount`.

---

## 13. Consulta de saldo

Para consulta e validação dos resultados existe:

```http
GET /api/v1/entries/balance
```

Ou para uma data específica:

```http
GET /api/v1/entries/balance?date=2026-08-30
```

Exemplo:

```json
{
  "date": "2026-08-30T00:00:00",
  "totalCredit": 250.00,
  "totalDebit": 30.00,
  "balance": 220.00,
  "transactionCount": 4
}
```

Caso não exista saldo para a data, a API retorna `404`.

---

## 14. Banco de dados

A persistência utiliza:
- SQL Server;
- Entity Framework Core;
- migrations.

Principais tabelas:

```text
Transactions
DailyBalances
OutboxMessage
```

### Transactions

```text
Id
Amount
Type
Description
CreatedAt
ConsolidatedAt
```

### DailyBalances

```text
Date
TotalCredit
TotalDebit
TransactionCount
```

O saldo é derivado de:

```text
TotalCredit - TotalDebit
```

### OutboxMessage

```text
Id
Type
Payload
CreatedAt
ProcessedAt
```

---

## 15. Execução local

A aplicação utiliza a connection string:

```text
ConnectionStrings:DefaultConnection
```

Em desenvolvimento, as migrations são aplicadas durante o startup.

Antes de executar, certifique-se de que o SQL Server está disponível e que a connection string aponta para o banco correto.

---

## 16. Docker

O projeto possui `Dockerfile` na raiz.

Build:

```bash
docker build -t financeiro-api .
```

Execução:

```bash
docker run -p 8080:8080 financeiro-api
```

A configuração do SQL Server deve ser fornecida conforme o ambiente.

Quando o SQL Server estiver em outro container, utilize o nome do serviço/container na connection string em vez de `localhost`.

---

## 17. Hangfire

O Hangfire é utilizado para o processamento assíncrono do Outbox.

O job recorrente é:

```text
process-outbox
```

Agendamento:

```text
* * * * *
```

Ou seja, o processamento é disparado a cada minuto.

O dashboard do Hangfire também é disponibilizado pela aplicação.

---

## 18. Testes

A suíte é dividida entre testes unitários e de integração.

Estrutura conceitual:

```text
Tests
├── Domain
│   ├── TransactionTests
│   ├── DailyBalanceTests
│   └── OutboxMessageTests
│
├── Application
│   ├── CreateEntryCommandValidatorTests
│   └── CreateEntryCommandHandlerTests
│
└── Infrastructure
    └── ConsolidationJobTests
```

### Testes unitários

Não dependem do SQL Server.

Cobrem principalmente:
- regras de `Transaction`;
- regras de `DailyBalance`;
- regras de `OutboxMessage`;
- validação;
- comportamento do Handler;
- interação com repositórios mockados.

### Testes de integração

A consolidação utiliza recursos específicos do SQL Server, como locks e transações. Por isso, esses cenários são executados contra SQL Server isolado em container.

A infraestrutura de testes:
1. inicia o SQL Server;
2. aplica migrations;
3. executa os testes;
4. limpa os dados entre cenários;
5. descarta o ambiente ao final.

---

## 19. Cenário principal de integração

Um cenário representativo utiliza:

```text
CREDIT 100
DEBIT   20
CREDIT 150
DEBIT   10
```

Resultado esperado:

```text
TotalCredit      = 250
TotalDebit       = 30
TransactionCount = 4
Balance          = 220
```

Esse teste valida o fluxo:

```text
Outbox
   ↓
Transaction
   ↓
DailyBalance
   ↓
ConsolidatedAt
   ↓
ProcessedAt
```

---

## 20. Teste de idempotência

O teste de idempotência simula o reprocessamento da mesma mensagem de Outbox depois que a transação já foi consolidada.

Primeiro processamento:

```text
TotalCredit      = 100
TransactionCount = 1
```

Após o reprocessamento da mesma mensagem:

```text
TotalCredit      = 100
TransactionCount = 1
```

O objetivo é garantir que retry/redelivery não produza uma segunda movimentação financeira.

---

## 21. Exemplo completo

Considerando:

```text
1. CREDIT 100
2. DEBIT   20
3. CREDIT 150
4. DEBIT   10
```

Depois da criação:

```text
Transactions
-------------
4 registros
```

Cada transação possui uma mensagem correspondente:

```text
OutboxMessage
-------------
4 registros
```

Após o processamento:

```text
Transactions
-------------
4 ConsolidatedAt preenchidos

OutboxMessage
-------------
4 ProcessedAt preenchidos

DailyBalances
-------------
1 registro

TotalCredit      = 250
TotalDebit       = 30
TransactionCount = 4
Balance          = 220
```

---

## 22. Decisões técnicas

### Por que Outbox?

Para evitar que a persistência do lançamento e o registro do evento sejam operações independentes.

### Por que Hangfire?

Para desacoplar o processamento da requisição HTTP e fornecer execução em background com retry.

### Por que `ConsolidatedAt`?

Para representar explicitamente o estado de consolidação e permitir idempotência.

### Por que `ProcessedAt`?

Para identificar mensagens do Outbox que já foram processadas.

### Por que SQL Server?

Porque o controle de concorrência utilizado na consolidação depende de mecanismos específicos do SQL Server.

### Por que separar testes unitários e de integração?

Regras de domínio e aplicação podem ser testadas rapidamente e sem infraestrutura. Concorrência, locks e transações devem ser validados em um banco que reproduza o comportamento real.

---

## 23. Tratamento de erros

O fluxo de criação utiliza `Result` para representar sucesso ou falha.

Erros de validação são tratados antes da criação das entidades.

Exceções ocorridas durante a criação são convertidas em resultado de falha.

No processamento do Outbox, os erros são registrados via logging e o mecanismo de retry do Hangfire pode executar novamente o job.

---

## 24. Observabilidade

A aplicação utiliza `ILogger` para registrar eventos relevantes, incluindo:

- mensagens encontradas;
- mensagens já processadas;
- transações inexistentes;
- transações já consolidadas;
- criação de `DailyBalance`;
- atualização de `DailyBalance`;
- consolidação concluída;
- conflitos de concorrência;
- erros de processamento.

---

## 25. Endpoints

### Criar lançamento

```http
POST /api/v1/entries
```

Exemplo:

```json
{
  "amount": 100.00,
  "type": "Credit",
  "description": "Venda"
}
```

Resposta:

```http
201 Created
```

### Consultar saldo

```http
GET /api/v1/entries/balance
```

ou:

```http
GET /api/v1/entries/balance?date=2026-08-30
```

---

## 26. OpenAPI / Scalar

Em ambiente de desenvolvimento, a aplicação disponibiliza documentação OpenAPI e interface Scalar para exploração dos endpoints.

---

## 27. Escopo e limitações

O endpoint de saldo foi criado como uma consulta simples ao consolidado diário para facilitar a validação da solução. Ele não pretende representar um extrato financeiro detalhado transação por transação.

A implementação mantém o escopo focado no problema proposto e evita abstrações adicionais que não agreguem valor direto ao fluxo.

---

## 28. Resumo do fluxo

```text
Cliente
  │
  ▼
POST /api/v1/entries
  │
  ▼
CreateEntryCommand
  │
  ▼
Validator
  │
  ▼
Transaction + OutboxMessage
  │
  ▼
SQL Server
  │
  ▼
Hangfire
  │
  ▼
ConsolidationJob
  │
  ▼
Transaction
  │
  ▼
DailyBalance
  │
  ├── TotalCredit
  ├── TotalDebit
  ├── TransactionCount
  └── Balance
```

A solução prioriza consistência financeira, processamento resiliente, idempotência e testabilidade, mantendo a implementação proporcional ao escopo do desafio.
