# API Contract — Student Fee & Due Ledger

Base URL: `http://localhost:8080`

> **Convention & Transparency Note:** The original assignment PDF specifies the exact HTTP methods, routes, query parameter `date=YYYY-MM-DD`, business field names `discountPercent` and `receivedAt`, and key HTTP status codes (`422` for overpayment, `409` for duplicate reversal). Where the assignment PDF leaves exact JSON property names, error schemas, or auxiliary parameters unspecified, they are explicitly marked **[Implementation Decision]** below. Once approved, this document is the authoritative contract for backend and frontend implementation.

---

## 1. Common Conventions `[Implementation Decision]`

- **Content-Type:** `application/json`
- **Numeric Types:** All monetary fields are whole Taka JSON integers (`int64` / C# `long`). `discountPercent` is a JSON number with up to 2 decimal places (`0` to `100`).
- **Timestamps:** All timestamps are ISO-8601 UTC strings ending in `Z` (e.g. `"2027-01-15T06:30:00Z"`). The frontend displays them in `Asia/Dhaka` (`UTC+6`).
- **Optional `Idempotency-Key` Header:** Supported on `POST /students/{studentId}/payments` and `POST /payments/{paymentId}/reversal`. Requests without this header succeed normally.

### Standard Error Response Envelope `[Implementation Decision]`

All `400`, `404`, `409`, `422`, and `500` responses return:

```json
{
  "error": {
    "code": "PAYMENT_EXCEEDS_DUE",
    "message": "Payment amount (5000) exceeds current due (3500).",
    "details": {
      "currentDue": 3500,
      "requestedAmount": 5000
    }
  }
}
```

| HTTP Status | Meaning | Typical Error `code` Values |
| :--- | :--- | :--- |
| `400 Bad Request` | Malformed JSON, missing/invalid fields, negative/zero amounts, invalid `discountPercent`, future `receivedAt`, blank reversal `reason`, invalid `date` format | `VALIDATION_ERROR`, `INVALID_INPUT`, `FUTURE_RECEIVED_AT` |
| `404 Not Found` | Branch, program, course, student, or payment ID does not exist | `BRANCH_NOT_FOUND`, `PROGRAM_NOT_FOUND`, `COURSE_NOT_FOUND`, `STUDENT_NOT_FOUND`, `PAYMENT_NOT_FOUND` |
| `409 Conflict` | Duplicate branch name/code, duplicate program/course name, duplicate student mobile, second reversal of a payment (**Assignment Mandatory**), or `Idempotency-Key` reused with a different payload | `CONFLICT`, `DUPLICATE_BRANCH`, `DUPLICATE_MOBILE`, `PAYMENT_ALREADY_REVERSED`, `IDEMPOTENCY_PAYLOAD_MISMATCH` |
| `422 Unprocessable Entity` | Payment exceeds current due (**Assignment Mandatory**), branch code capacity exhausted (`> 100`), or receipt counter exhausted (`> 99999999`) | `PAYMENT_EXCEEDS_DUE`, `BRANCH_CODE_CAPACITY_EXHAUSTED`, `RECEIPT_COUNTER_EXHAUSTED` |
| `500 Internal Server Error` | Unhandled server or database failure | `INTERNAL_SERVER_ERROR` |

---

## 2. Required Endpoints (1–11)

### 1. Create a Branch — `POST /branches`

- **Assignment Spec:** `POST /branches` — Create a branch.
- **Implementation Decisions:**
  - Accepts `name` (required, non-blank, max 150 chars) and optional `code` (2 numeric digits `"00"`–`"99"`). If `code` is omitted, the server assigns the next unused two-digit code starting from `"00"`.
  - Atomically creates the branch's `branch_receipt_counters` row initialized to `0`.
  - Invalidates the Redis branches cache after commit.

**Request:**
```json
{
  "name": "Dhaka Main Branch",
  "code": "01"
}
```
*(Note: `code` is optional; omit or pass `null` to auto-assign.)*

**Response (`201 Created`):**
```json
{
  "id": 1,
  "code": "01",
  "name": "Dhaka Main Branch",
  "createdAt": "2026-12-07T06:00:00Z"
}
```

**Errors:** `400` (invalid name or non-2-digit `code`), `409` (duplicate branch name or code), `422` (all 100 branch codes `"00"`–`"99"` exhausted), `500`.

---

### 2. Get All Branches — `GET /branches`

- **Assignment Spec:** `GET /branches` — Get all branches.
- **Implementation Decisions:** Reads from Redis cache-aside (`branches:all`) with fallback to PostgreSQL, ordered by `code` ascending.

**Response (`200 OK`):**
```json
[
  {
    "id": 1,
    "code": "01",
    "name": "Dhaka Main Branch",
    "createdAt": "2026-12-07T06:00:00Z"
  }
]
```

**Errors:** `500`.

---

### 3. Create a Program with Courses — `POST /programs`

- **Assignment Spec:** `POST /programs` — Create a program with courses.
- **Implementation Decisions:**
  - `name` (required, non-blank, unique case-insensitively).
  - `courses` (required, non-empty array of `{ "name": string, "fee": long > 0 }`; course names must be unique within the program).
  - Invalidates the Redis programs cache after commit.

**Request:**
```json
{
  "name": "Web Development - Spring 2027 Batch",
  "courses": [
    { "name": "Frontend", "fee": 12000 },
    { "name": "Backend", "fee": 15000 },
    { "name": "Database", "fee": 8000 }
  ]
}
```

**Response (`201 Created`):**
```json
{
  "id": 1,
  "name": "Web Development - Spring 2027 Batch",
  "createdAt": "2026-12-07T06:05:00Z",
  "courses": [
    { "id": 1, "programId": 1, "name": "Frontend", "fee": 12000, "updatedAt": "2026-12-07T06:05:00Z" },
    { "id": 2, "programId": 1, "name": "Backend", "fee": 15000, "updatedAt": "2026-12-07T06:05:00Z" },
    { "id": 3, "programId": 1, "name": "Database", "fee": 8000, "updatedAt": "2026-12-07T06:05:00Z" }
  ]
}
```

**Errors:** `400` (blank program/course name, empty courses list, duplicate course name in payload, `fee <= 0`), `409` (duplicate program name), `500`.

---

### 4. Get All Programs with Courses and Current Fees — `GET /programs`

- **Assignment Spec:** `GET /programs` — Get all programs with courses and current fees.
- **Implementation Decisions:** Reads from Redis cache-aside (`programs:all`) with fallback to PostgreSQL, ordered by `program.id` ascending and `course.id` ascending.

**Response (`200 OK`):**
```json
[
  {
    "id": 1,
    "name": "Web Development - Spring 2027 Batch",
    "createdAt": "2026-12-07T06:05:00Z",
    "courses": [
      { "id": 1, "programId": 1, "name": "Frontend", "fee": 12000, "updatedAt": "2026-12-07T06:05:00Z" },
      { "id": 2, "programId": 1, "name": "Backend", "fee": 15000, "updatedAt": "2026-12-07T06:05:00Z" },
      { "id": 3, "programId": 1, "name": "Database", "fee": 8000, "updatedAt": "2026-12-07T06:05:00Z" }
    ]
  }
]
```

**Errors:** `500`.

---

### 5. Update Course Fee — `PATCH /courses/{courseId}`

- **Assignment Spec:** `PATCH /courses/{courseId}` — Update course fee.
- **Business Rule:** Does **not** modify any existing student's enrollment snapshot.
- **Implementation Decisions:**
  - `fee` (required, whole Taka `long > 0`).
  - Invalidates Redis programs cache after commit.

**Request:**
```json
{
  "fee": 13500
}
```

**Response (`200 OK`):**
```json
{
  "id": 1,
  "programId": 1,
  "name": "Frontend",
  "fee": 13500,
  "updatedAt": "2026-12-07T06:10:00Z"
}
```

**Errors:** `400` (`fee <= 0` or invalid `courseId`), `404` (course not found), `500`.

---

### 6. Enroll a Student — `POST /students`

- **Assignment Spec:** `POST /students` — Enroll a student.
- **Assignment Field Rules:** `discountPercent` must be `0` to `100` with at most 2 decimal places. Admission requires student name, mobile number, admission branch, program, and one or more courses from that program.
- **Implementation Decisions:**
  - Request fields: `name`, `mobileNumber`, `branchId` (admission branch), `programId`, `courseIds` (non-empty distinct array of course IDs belonging to `programId`), `discountPercent` (default `0` if omitted? Better: required numeric field `0`..`100` to keep contract explicit).
  - Returns full admission summary including course-wise fees, allocated discounts, payables, total fee, discount, payable, and initial due (`== totalPayable`).

**Request:**
```json
{
  "name": "Rahim Uddin",
  "mobileNumber": "01711000001",
  "branchId": 1,
  "programId": 1,
  "courseIds": [1, 2],
  "discountPercent": 15.0
}
```

**Response (`201 Created`):**
```json
{
  "id": 1,
  "name": "Rahim Uddin",
  "mobileNumber": "01711000001",
  "branchId": 1,
  "branchCode": "01",
  "branchName": "Dhaka Main Branch",
  "programId": 1,
  "programName": "Web Development - Spring 2027 Batch",
  "totalFee": 27000,
  "discountPercent": 15.0,
  "totalDiscount": 4050,
  "totalPayable": 22950,
  "totalPaid": 0,
  "due": 22950,
  "enrolledAt": "2026-12-07T06:15:00Z",
  "courses": [
    {
      "courseId": 1,
      "courseName": "Frontend",
      "fee": 12000,
      "discount": 1800,
      "payable": 10200
    },
    {
      "courseId": 2,
      "courseName": "Backend",
      "fee": 15000,
      "discount": 2250,
      "payable": 12750
    }
  ]
}
```

**Errors:** `400` (blank name/mobile, empty/duplicate `courseIds`, course does not belong to `programId`, `discountPercent < 0` or `> 100` or `> 2` decimal places), `404` (branch, program, or any course not found), `409` (duplicate `mobileNumber`), `500`.

---

### 7. Get All Students with Due — `GET /students`

- **Assignment Spec:** `GET /students` — Get all students with due.
- **Implementation Decisions:**
  - Supports optional query parameter `?search=<text>` (case-insensitive substring match against student `name` or `mobileNumber` to serve the Student List screen directly). When omitted, returns all students ordered by `id` descending (newest first).
  - Due is computed authoritatively in PostgreSQL as `totalPayable - SUM(non-reversed payments)`.

**Response (`200 OK`):**
```json
[
  {
    "id": 1,
    "name": "Rahim Uddin",
    "mobileNumber": "01711000001",
    "branchId": 1,
    "branchName": "Dhaka Main Branch",
    "programId": 1,
    "programName": "Web Development - Spring 2027 Batch",
    "totalFee": 27000,
    "discountPercent": 15.0,
    "totalDiscount": 4050,
    "totalPayable": 22950,
    "totalPaid": 10000,
    "due": 12950,
    "enrolledAt": "2026-12-07T06:15:00Z"
  }
]
```

**Errors:** `500`.

---

### 8. Get Complete Student Account Details — `GET /students/{studentId}`

- **Assignment Spec:** `GET /students/{studentId}` — Get complete student account details.
- **UI & Business Rules:** Must expose course-wise fee, discount, payable, total payable, total paid, due, all payments, and reversals.
- **Implementation Decisions:**
  - Returns student & enrollment snapshot details, `courses` breakdown, `payments` ordered chronologically (`receivedAt` asc, `id` asc) with nested `reversal` (`null` if not reversed), and a flattened `reversals` array for convenient UI rendering.

**Response (`200 OK`):**
```json
{
  "id": 1,
  "name": "Rahim Uddin",
  "mobileNumber": "01711000001",
  "branchId": 1,
  "branchCode": "01",
  "branchName": "Dhaka Main Branch",
  "programId": 1,
  "programName": "Web Development - Spring 2027 Batch",
  "totalFee": 27000,
  "discountPercent": 15.0,
  "totalDiscount": 4050,
  "totalPayable": 22950,
  "totalPaid": 10000,
  "due": 12950,
  "enrolledAt": "2026-12-07T06:15:00Z",
  "courses": [
    {
      "courseId": 1,
      "courseName": "Frontend",
      "fee": 12000,
      "discount": 1800,
      "payable": 10200
    },
    {
      "courseId": 2,
      "courseName": "Backend",
      "fee": 15000,
      "discount": 2250,
      "payable": 12750
    }
  ],
  "payments": [
    {
      "id": 10,
      "receiptNumber": "0100000001",
      "branchId": 1,
      "branchCode": "01",
      "branchName": "Dhaka Main Branch",
      "amount": 5000,
      "receivedAt": "2026-12-07T07:00:00Z",
      "isReversed": true,
      "reversal": {
        "id": 3,
        "paymentId": 10,
        "receiptNumber": "0100000001",
        "branchId": 1,
        "branchName": "Dhaka Main Branch",
        "amount": 5000,
        "reason": "Wrong amount entered by cashier",
        "reversedAt": "2026-12-07T07:05:00Z"
      }
    },
    {
      "id": 11,
      "receiptNumber": "0100000002",
      "branchId": 1,
      "branchCode": "01",
      "branchName": "Dhaka Main Branch",
      "amount": 10000,
      "receivedAt": "2026-12-07T07:10:00Z",
      "isReversed": false,
      "reversal": null
    }
  ],
  "reversals": [
    {
      "id": 3,
      "paymentId": 10,
      "receiptNumber": "0100000001",
      "branchId": 1,
      "branchName": "Dhaka Main Branch",
      "amount": 5000,
      "reason": "Wrong amount entered by cashier",
      "reversedAt": "2026-12-07T07:05:00Z"
    }
  ]
}
```

**Errors:** `400` (invalid `studentId`), `404` (student not found), `500`.

---

### 9. Receive a Payment — `POST /students/{studentId}/payments`

- **Assignment Spec:** `POST /students/{studentId}/payments` — Receive a payment.
- **Assignment Rules:**
  - `amount > 0` (whole Taka).
  - `receivedAt` optional; if omitted, server UTC now; cannot be in the future.
  - Payment exceeding current due returns `422 Unprocessable Entity`.
  - Issues sequential 10-digit receipt `BBSSSSSSSS` for receiving `branchId`.
- **Implementation Decisions:**
  - Request fields: `branchId` (required receiving branch ID), `amount` (required `long > 0`), `receivedAt` (optional ISO-8601 UTC timestamp).
  - Optional header: `Idempotency-Key`.

**Request:**
```json
{
  "branchId": 2,
  "amount": 10000,
  "receivedAt": "2026-12-07T07:10:00Z"
}
```
*(Note: `receivedAt` may be omitted or `null`.)*

**Response (`201 Created`):**
```json
{
  "id": 11,
  "studentId": 1,
  "receiptNumber": "0200000001",
  "branchId": 2,
  "branchCode": "02",
  "branchName": "Chattogram Branch",
  "amount": 10000,
  "receivedAt": "2026-12-07T07:10:00Z",
  "totalPayable": 22950,
  "totalPaid": 10000,
  "due": 12950
}
```

**Errors:** `400` (`amount <= 0`, invalid `branchId`, `receivedAt` in the future), `404` (student or receiving branch not found), `409` (`Idempotency-Key` reused with different payload), `422` (`amount > current due` or receipt counter `> 99999999`), `500`.

---

### 10. Reverse a Payment — `POST /payments/{paymentId}/reversal`

- **Assignment Spec:** `POST /payments/{paymentId}/reversal` — Reverse a payment.
- **Assignment Rules:**
  - Reversal `reason` is required and non-blank.
  - A second reversal attempt must return `409 Conflict`.
  - Original payment row and receipt number remain untouched.
- **Implementation Decisions:**
  - Request fields: `reason` (required non-blank string, max 500 chars).
  - Optional header: `Idempotency-Key`.

**Request:**
```json
{
  "reason": "Wrong amount entered by cashier"
}
```

**Response (`201 Created`):**
```json
{
  "id": 3,
  "paymentId": 10,
  "studentId": 1,
  "receiptNumber": "0100000001",
  "branchId": 1,
  "branchName": "Dhaka Main Branch",
  "amount": 5000,
  "reason": "Wrong amount entered by cashier",
  "reversedAt": "2026-12-07T07:05:00Z",
  "totalPayable": 22950,
  "totalPaid": 0,
  "due": 22950
}
```

**Errors:** `400` (blank/missing `reason`), `404` (payment not found), `409` (payment already reversed OR `Idempotency-Key` reused with different payload), `500`.

---

### 11. Get Daily Collection Report — `GET /branches/{branchId}/collections?date=YYYY-MM-DD`

- **Assignment Spec:** `GET /branches/{branchId}/collections?date=YYYY-MM-DD` — Get daily collection report.
- **Assignment Rules:**
  - `date` interpreted as `Asia/Dhaka` (`UTC+6`) calendar date (`YYYY-MM-DD`).
  - Payments counted by `receivedAt` date at `receiving_branch_id`.
  - Reversals counted by `reversedAt` date attributed to `original_branch_id`.
  - Later reversals never alter earlier day reports.
- **Implementation Decisions:**
  - `date` query parameter is required and strictly validated as `YYYY-MM-DD`.
  - Returns branch info, `date`, summary totals (`totalCollected`, `totalReversed`, `netCollection`), and itemized `payments` and `reversals` lists for reconciliation.

**Response (`200 OK`):**
```json
{
  "branchId": 1,
  "branchCode": "01",
  "branchName": "Dhaka Main Branch",
  "date": "2026-12-07",
  "timezone": "Asia/Dhaka",
  "totalCollected": 15000,
  "totalReversed": 5000,
  "netCollection": 10000,
  "payments": [
    {
      "paymentId": 10,
      "receiptNumber": "0100000001",
      "studentId": 1,
      "studentName": "Rahim Uddin",
      "mobileNumber": "01711000001",
      "amount": 5000,
      "receivedAt": "2026-12-07T07:00:00Z"
    },
    {
      "paymentId": 12,
      "receiptNumber": "0100000002",
      "studentId": 2,
      "studentName": "Karim Hasan",
      "mobileNumber": "01811000002",
      "amount": 10000,
      "receivedAt": "2026-12-07T08:30:00Z"
    }
  ],
  "reversals": [
    {
      "reversalId": 3,
      "paymentId": 10,
      "receiptNumber": "0100000001",
      "studentId": 1,
      "studentName": "Rahim Uddin",
      "mobileNumber": "01711000001",
      "amount": 5000,
      "reason": "Wrong amount entered by cashier",
      "reversedAt": "2026-12-07T07:05:00Z"
    }
  ]
}
```

**Errors:** `400` (missing or invalid `date` format), `404` (branch not found), `500`.

---

## 3. Optional Bonus Endpoint (Deferred Until Core Complete) `[Implementation Decision]`

- `GET /branches/{branchId}/due-report` *(Assignment Section 1.6A Bonus)*: Returns total due of all students enrolled in `branchId`, grouped by program. Not required by any mandatory workflow and will only be added after all 11 mandatory endpoints are verified.

