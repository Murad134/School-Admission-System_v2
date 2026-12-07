# System Architecture — Student Fee & Due Ledger

## 1. Architectural Overview

The system is built as a **Modular Monolith** using **.NET 8+ / ASP.NET Core Web API** for the backend, **React + TypeScript + Vite** for the frontend, **PostgreSQL** as the transactional source of truth, and **Redis** strictly as a best-effort reference-data cache.

A modular monolith keeps operational complexity proportionate to the assignment while enforcing clean separation of concerns, strict financial invariants, and horizontal scalability across multiple stateless backend instances.

### 1.1 Logical Layers & Dependency Direction

```text
+---------------------------------------------------------------+
|                          API Layer                            |
|  Controllers, Contracts, Validators, Exception Middleware     |
+-------------------------------+-------------------------------+
                                | depends on
                                v
+---------------------------------------------------------------+
|                      Application Layer                        |
|  Use-Case Services, Transaction Coordination, Cache Interfaces|
+-------------------------------+-------------------------------+
                                | depends on
                                v
+---------------------------------------------------------------+
|                        Domain Layer                           |
|  Entities, Financial Calculators, Domain Rules & Invariants   |
+---------------------------------------------------------------+
                                ^
                                | implements interfaces from
+-------------------------------+-------------------------------+
|                    Infrastructure Layer                       |
|  EF Core + Npgsql (PostgreSQL), FOR UPDATE Locks, Redis Cache |
+---------------------------------------------------------------+
```

*Composition Root (`Program.cs`)* wires `Infrastructure` implementations to `Application` interfaces via Dependency Injection.

| Layer | Folder(s) | Responsibilities |
| :--- | :--- | :--- |
| **Domain** | `Domain/` | Core entities, financial calculation logic (discount rounding, largest-remainder course allocation, due formula), receipt formatting (`BBSSSSSSSS`), domain invariants. Has **zero** dependency on EF Core, ASP.NET, or Redis. |
| **Application** | `Application/` | Orchestrates the 11 use cases, defines transaction boundaries, enforces idempotency rules, coordinates reference-cache reads/invalidations, converts `Asia/Dhaka` business dates to UTC intervals, maps domain models to response contracts. |
| **Infrastructure** | `Infrastructure/` | EF Core `AppDbContext` + Npgsql PostgreSQL configurations/migrations, pessimistic `SELECT ... FOR UPDATE` queries, PostgreSQL unique/check constraint error translation, Redis `StackExchange.Redis` cache-aside with graceful fallback. |
| **API** | `Controllers/`, `Contracts/`, `Validators/`, `Middleware/`, `Configuration/` | Thin HTTP endpoints matching the exact 11 routes, input schema validation, `Idempotency-Key` header extraction, centralized exception-to-HTTP-status mapping (`400`, `404`, `409`, `422`, `500`), CORS & environment binding. |

### 1.2 Where Business Rules & Transaction Boundaries Live

- **Pure financial calculations & invariants** (discount rounding `MidpointRounding.AwayFromZero`, largest-remainder course allocation, `BBSSSSSSSS` formatting, `receivedAt` future validation, reversal reason non-blank check) live in the **Domain** layer so they can be unit-tested in isolation without a database.
- **Stateful workflows & transaction boundaries** (`EnrollStudent`, `ReceivePayment`, `ReversePayment`, `CreateBranch`, `CreateProgram`, `UpdateCourseFee`) live in the **Application** layer, executed inside explicit PostgreSQL `BEGIN ... COMMIT/ROLLBACK` transactions coordinated through `Infrastructure`.
- **Database constraints** (`UNIQUE`, `CHECK`, `FOREIGN KEY`) act as the final integrity safeguard even if an application bug or race condition occurs.
- **Controllers are thin:** they validate basic HTTP input shape, extract headers/params, call one Application service method, and return the mapped HTTP status and JSON contract.

### 1.3 EF Core, PostgreSQL & Multi-Instance Consistency

- **Multiple backend instances** run completely statelessly behind a load balancer on port `8080`.
- **No in-memory locks** (`lock`, `SemaphoreSlim`) and **no Redis distributed locks** are used for financial correctness.
- **PostgreSQL is the single concurrency coordinator and source of truth.** Row-level pessimistic locks (`SELECT ... FOR UPDATE`) serialize concurrent operations for the same student and serialize receipt counter increments per receiving branch across **all** backend instances.
- EF Core executes inside an explicit `IDbContextTransaction` (`IsolationLevel.ReadCommitted` with explicit `FOR UPDATE` row locks, or `Serializable` where appropriate such as branch code auto-assignment). Read-Committed + `FOR UPDATE` on the canonical lock targets avoids unnecessary serialization failures across unrelated students while strictly serializing same-student operations.

### 1.4 Redis Caching Strategy

- **Scope (Reference Data Only):**
  - `GET /branches` (branch list with immutable codes)
  - `GET /programs` (programs with nested courses and current fees)
  - Individual course lookup metadata if needed for validation/read optimization
- **Strictly Excluded from Redis:**
  - Student due amounts (never cached as authoritative)
  - Payment records & payment history
  - Reversal records
  - Branch receipt counters
  - Idempotency records
- **Pattern:** Cache-Aside with configurable TTL (e.g., `REDIS_CACHE_TTL_SECONDS`, default `300s`).
- **Invalidation:** Explicit key deletion immediately after committed `POST /branches`, `POST /programs`, and `PATCH /courses/{courseId}` mutations.
- **Resilience / Fallback:** Every Redis read/write/delete is wrapped with resilience handling and short timeouts. If Redis is down, disconnected, or times out, the application logs a warning and seamlessly falls back to PostgreSQL with zero user-facing failure.

---

## 2. System & Sequence Diagrams

### 2.1 Overall System Architecture

```mermaid
flowchart LR
    UI["React + Vite SPA (Cashier / Admin UI)"]
    LB["HTTP / Load Balancer (:8080)"]
    API1["ASP.NET Core Instance 1"]
    API2["ASP.NET Core Instance 2"]
    PG[("PostgreSQL (Source of Truth + Row Locks)")]
    RD[("Redis (Reference Data Cache Only)")]

    UI -->|"REST JSON + Optional Idempotency-Key"| LB
    LB --> API1
    LB --> API2
    API1 -->|"Transactional Read/Write + FOR UPDATE"| PG
    API2 -->|"Transactional Read/Write + FOR UPDATE"| PG
    API1 -.->|"Cache-Aside Branches/Programs (Fallback to PG)"| RD
    API2 -.->|"Cache-Aside Branches/Programs (Fallback to PG)"| RD
```

### 2.2 Database Entity-Relationship Diagram (ERD)

```mermaid
erDiagram
    BRANCH ||--o{ ENROLLMENT : "admits at"
    BRANCH ||--|| BRANCH_RECEIPT_COUNTER : "owns"
    BRANCH ||--o{ PAYMENT : "receives at"
    BRANCH ||--o{ PAYMENT_REVERSAL : "attributed to"
    PROGRAM ||--|{ COURSE : "contains"
    PROGRAM ||--o{ ENROLLMENT : "enrolled in"
    STUDENT ||--|| ENROLLMENT : "has one (assignment scope)"
    ENROLLMENT ||--|{ ENROLLMENT_COURSE : "snapshots"
    COURSE ||--o{ ENROLLMENT_COURSE : "referenced by"
    STUDENT ||--o{ PAYMENT : "makes"
    ENROLLMENT ||--o{ PAYMENT : "settles"
    PAYMENT ||--o| PAYMENT_REVERSAL : "reversed by (max 1)"
    STUDENT ||--o{ PAYMENT_REVERSAL : "subject of"
    ENROLLMENT ||--o{ PAYMENT_REVERSAL : "adjusts due for"

    BRANCH {
        bigint id PK
        char_2 code UK "Immutable 00..99"
        varchar name UK
        timestamptz created_at
    }
    BRANCH_RECEIPT_COUNTER {
        bigint branch_id PK,FK
        bigint last_number "0..99999999"
    }
    PROGRAM {
        bigint id PK
        varchar name UK
        timestamptz created_at
    }
    COURSE {
        bigint id PK
        bigint program_id FK
        varchar name
        bigint fee "Whole Taka > 0"
        timestamptz updated_at
    }
    STUDENT {
        bigint id PK
        varchar name
        varchar mobile_number UK
        timestamptz created_at
    }
    ENROLLMENT {
        bigint id PK
        bigint student_id UK,FK
        bigint admission_branch_id FK
        bigint program_id FK
        varchar program_name_snapshot
        bigint total_fee
        numeric discount_percent
        bigint total_discount
        bigint total_payable
        timestamptz enrolled_at
    }
    ENROLLMENT_COURSE {
        bigint id PK
        bigint enrollment_id FK
        bigint course_id FK
        varchar course_name_snapshot
        bigint fee_snapshot
        bigint allocated_discount
        bigint payable_amount
    }
    PAYMENT {
        bigint id PK
        bigint student_id FK
        bigint enrollment_id FK
        bigint receiving_branch_id FK
        char_10 receipt_number UK "BBSSSSSSSS"
        bigint amount "Whole Taka > 0"
        timestamptz received_at
        timestamptz created_at
    }
    PAYMENT_REVERSAL {
        bigint id PK
        bigint payment_id UK,FK
        bigint student_id FK
        bigint enrollment_id FK
        bigint original_branch_id FK
        bigint amount "Matches payment amount"
        text reason "Non-blank"
        timestamptz reversed_at
    }
    IDEMPOTENCY_RECORD {
        bigint id PK
        varchar operation_type "PAYMENT | REVERSAL"
        varchar resource_id "studentId | paymentId"
        varchar idempotency_key
        char_64 request_hash
        int status_code
        jsonb response_body
        timestamptz created_at
    }
```

### 2.3 Admission Workflow

```mermaid
flowchart TD
    A["POST /students (name, mobile, branchId, programId, courseIds, discountPercent)"] --> B["Validate Input (non-empty courses, discount 0..100 max 2 decimals)"]
    B -->|"Invalid"| ERR400["Return HTTP 400"]
    B -->|"Valid"| TX["BEGIN PostgreSQL Transaction"]
    TX --> C["Verify Branch, Program, and all CourseIds belong to Program"]
    C -->|"Not Found / Mismatch"| RB404["ROLLBACK and Return 404 or 400"]
    C -->|"Found"| D["Calculate Total Fee = Sum of current course fees"]
    D --> E["Total Discount = Round(Total Fee * discountPercent / 100, AwayFromZero)"]
    E --> F["Allocate Course Discounts via Largest Remainder (tie: higher fee, lower courseId)"]
    F --> G["Insert Student, Enrollment (with totals), and EnrollmentCourse snapshots"]
    G -->|"Duplicate mobile or constraint error"| RB409["ROLLBACK and Return 409 / 422"]
    G -->|"Success"| COM["COMMIT Transaction and Return HTTP 201"]
```

### 2.4 Payment Transaction Sequence (Locking, Receipt & Idempotency)

```mermaid
sequenceDiagram
    autonumber
    actor Cashier
    participant API as "Payment Controller & Service"
    participant PG as "PostgreSQL"

    Cashier->>API: POST /students/{studentId}/payments (+ optional Idempotency-Key)
    API->>API: Validate amount > 0, branchId present, receivedAt <= UTC Now
    alt Validation fails
        API-->>Cashier: 400 Bad Request (no DB lock or counter touched)
    end

    API->>PG: BEGIN TRANSACTION
    Note over API,PG: Canonical Lock Step 1: Lock Student & Enrollment first
    API->>PG: SELECT s.id, e.* FROM students s JOIN enrollments e ON e.student_id = s.id WHERE s.id = :studentId FOR UPDATE OF s, e
    alt Student not found
        API->>PG: ROLLBACK
        API-->>Cashier: 404 Not Found
    end

    opt Idempotency-Key provided
        API->>PG: SELECT * FROM idempotency_records WHERE operation_type='PAYMENT' AND resource_id=:studentId AND idempotency_key=:key
        alt Record exists & request_hash matches
            API->>PG: ROLLBACK (read-only replay)
            API-->>Cashier: Replay stored status_code + response_body
        else Record exists & request_hash differs
            API->>PG: ROLLBACK
            API-->>Cashier: 409 Conflict (Idempotency payload mismatch)
        end
    end

    API->>PG: Verify receiving_branch_id exists in branches
    alt Branch not found
        API->>PG: ROLLBACK
        API-->>Cashier: 404 Not Found
    end

    API->>PG: SELECT COALESCE(SUM(p.amount), 0) FROM payments p LEFT JOIN payment_reversals r ON r.payment_id = p.id WHERE p.enrollment_id = :enrollmentId AND r.id IS NULL
    API->>API: due = enrollment.total_payable - validPaidSum
    alt amount > due
        API->>PG: ROLLBACK (counter untouched, zero receipt gap)
        API-->>Cashier: 422 Unprocessable Entity (Payment exceeds due)
    end

    Note over API,PG: Canonical Lock Step 2: Lock Branch Counter ONLY after all checks pass
    API->>PG: SELECT b.code, c.last_number FROM branches b JOIN branch_receipt_counters c ON c.branch_id = b.id WHERE b.id = :branchId FOR UPDATE OF c
    API->>API: nextNumber = last_number + 1; validate <= 99999999; receipt = BB + 8-digit zero-padded
    API->>PG: UPDATE branch_receipt_counters SET last_number = :nextNumber WHERE branch_id = :branchId
    API->>PG: INSERT INTO payments (..., receipt_number, amount, received_at)
    opt Idempotency-Key provided
        API->>PG: INSERT INTO idempotency_records (PAYMENT, studentId, key, hash, 201, response_json)
    end

    alt Commit succeeds
        API->>PG: COMMIT TRANSACTION
        API-->>Cashier: 201 Created (receipt, amount, receivedAt, updated due)
    else Any DB error / constraint failure
        API->>PG: ROLLBACK TRANSACTION (counter increment rolled back, zero gaps)
        API-->>Cashier: 409 / 500 Error
    end
```

### 2.5 Reversal Transaction Sequence (Locking, Uniqueness & Immutability)

```mermaid
sequenceDiagram
    autonumber
    actor Cashier
    participant API as "Reversal Controller & Service"
    participant PG as "PostgreSQL"

    Cashier->>API: POST /payments/{paymentId}/reversal (+ optional Idempotency-Key)
    API->>API: Validate reason is non-blank
    alt Reason blank or invalid
        API-->>Cashier: 400 Bad Request
    end

    API->>PG: SELECT id, student_id, enrollment_id, receiving_branch_id, amount FROM payments WHERE id = :paymentId
    alt Payment not found
        API-->>Cashier: 404 Not Found
    end

    API->>PG: BEGIN TRANSACTION
    Note over API,PG: Same Canonical Lock Step 1: Lock Student & Enrollment first
    API->>PG: SELECT s.id, e.* FROM students s JOIN enrollments e ON e.student_id = s.id WHERE s.id = :studentId FOR UPDATE OF s, e

    opt Idempotency-Key provided
        API->>PG: SELECT * FROM idempotency_records WHERE operation_type='REVERSAL' AND resource_id=:paymentId AND idempotency_key=:key
        alt Record exists & request_hash matches
            API->>PG: ROLLBACK
            API-->>Cashier: Replay stored status_code + response_body
        else Record exists & request_hash differs
            API->>PG: ROLLBACK
            API-->>Cashier: 409 Conflict (Idempotency payload mismatch)
        end
    end

    API->>PG: SELECT id FROM payment_reversals WHERE payment_id = :paymentId
    alt Reversal already exists
        API->>PG: ROLLBACK
        API-->>Cashier: 409 Conflict (Payment already reversed)
    end

    Note over API,PG: Payment row and BranchReceiptCounter are NEVER modified
    API->>PG: INSERT INTO payment_reversals (payment_id, student_id, enrollment_id, original_branch_id, amount, reason, reversed_at)
    opt Idempotency-Key provided
        API->>PG: INSERT INTO idempotency_records (REVERSAL, paymentId, key, hash, 201, response_json)
    end

    alt Commit succeeds
        API->>PG: COMMIT TRANSACTION
        API-->>Cashier: 201 Created (reversal record + updated due)
    else Unique constraint violation on payment_id
        API->>PG: ROLLBACK TRANSACTION
        API-->>Cashier: 409 Conflict (Payment already reversed)
    end
```

### 2.6 Daily Collection Reporting Flow (`Asia/Dhaka`)

```mermaid
flowchart TD
    REQ["GET /branches/{branchId}/collections?date=YYYY-MM-DD"] --> VAL["Validate branchId exists & date matches YYYY-MM-DD"]
    VAL -->|"Invalid"| ERR["Return 400 or 404"]
    VAL -->|"Valid"| TZ["Compute Dhaka Day Boundaries in UTC (Asia/Dhaka = UTC+6)"]
    TZ --> BOUND["startUtc = (date 00:00:00 Dhaka) in UTC; nextDayStartUtc = (date+1 00:00:00 Dhaka) in UTC"]
    BOUND --> Q1["Query payments WHERE receiving_branch_id = branchId AND received_at >= startUtc AND received_at < nextDayStartUtc"]
    BOUND --> Q2["Query payment_reversals WHERE original_branch_id = branchId AND reversed_at >= startUtc AND reversed_at < nextDayStartUtc"]
    Q1 --> AGG["totalCollected = SUM(payments.amount)"]
    Q2 --> AGG2["totalReversed = SUM(reversals.amount)"]
    AGG --> NET["netCollection = totalCollected - totalReversed"]
    AGG2 --> NET
    NET --> RESP["Return 200 OK (Branch, Date, Totals, Payments, Reversals)"]
```

---

## 3. Locking & Transaction Safety Analysis

### 3.1 Canonical Lock Order

Every financial mutation in the system follows one strict partial order:

1. **Lock Level 1 (`students` + `enrollments`):** `SELECT ... FROM students s JOIN enrollments e ON e.student_id = s.id WHERE s.id = @studentId FOR UPDATE OF s, e`
2. **Lock Level 2 (`branch_receipt_counters`):** `SELECT ... FROM branch_receipt_counters WHERE branch_id = @receivingBranchId FOR UPDATE` *(acquired ONLY during a valid payment after all validation, idempotency, and due checks have passed)*.

### 3.2 Why Deadlocks & Races Cannot Occur

1. **Same-student concurrent payment + payment:** Both transactions contend on Lock Level 1 for the same `studentId`. The second waits until the first commits or rolls back, then recalculates `due` against the freshly committed payment row. Overpayment is impossible.
2. **Same-student concurrent payment + reversal:** Both transactions contend on Lock Level 1 for the same `studentId` (reversal resolves `studentId` from the immutable `payments` row before locking). Neither can inspect a stale `due` or stale reversal state.
3. **Cross-student concurrent payments at the same branch:** Both acquire Lock Level 1 for *different* students simultaneously without blocking each other, then serialize briefly on Lock Level 2 (`branch_receipt_counters` for `@receivingBranchId`) only to increment the counter and insert the payment. Lock Level 2 is held for microseconds, ensuring high throughput during admission season.
4. **Cross-branch deadlock freedom:** A transaction locks at most one student (Level 1) and at most one branch counter (Level 2), always in the direction `Level 1 -> Level 2`. Cycles in the wait-for graph are impossible.
5. **No receipt number waste:** Lock Level 2 is never acquired until `amount <= due`, `receivedAt <= now`, and idempotency checks succeed. If any subsequent DB write fails, `ROLLBACK` reverts the counter increment atomically.

### 3.3 Idempotency Race Handling

- Because `IdempotencyRecord` inserts happen inside the same transaction *after* acquiring Lock Level 1 on `studentId`, two simultaneous identical retries for the same `studentId` (payment) or `paymentId` (reversal) serialize on Lock Level 1.
- The first commits the operation and the `idempotency_records` row; the second wakes up, reads the committed `idempotency_records` row, verifies `request_hash`, and replays the exact saved response (or returns `409` if payload differs).
- As a defense-in-depth safeguard, the database enforces `UNIQUE (operation_type, resource_id, idempotency_key)`.
