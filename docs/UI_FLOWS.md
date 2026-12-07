# UI Flows & Screen Wireframes — Student Fee & Due Ledger

## 1. Global Application Shell & Cross-Cutting Rules

### 1.1 Top Navigation Bar & Global Branch Dropdown

Every screen shares a persistent top shell:

```text
+---------------------------------------------------------------------------------------------------+
| Student Fee & Due Ledger     [Setup] [Admission] [Students] [Daily Collection]                    |
|                                                                                                   |
| Active Cashier Branch (Payment Receiving): [ 01 - Dhaka Main Branch v ]  |  Time: Asia/Dhaka +06  |
+---------------------------------------------------------------------------------------------------+
```

- **Global Branch Dropdown (`Active Cashier Branch`):**
  - Populated from `GET /branches` on app load and refreshed when a new branch is created in Setup.
  - Persisted in client state (and `localStorage` so accidental refreshes keep the cashier's branch selected, falling back safely to the first branch if unavailable).
  - **Explicitly governs payment receiving:** Every payment recorded on Student Details uses this selected branch as `branchId` (and issues a receipt prefixed with its 2-digit `BB` branch code).
  - **Distinct from Admission Branch:** The Admission screen has its own explicit **Admission Branch** selector so a cashier at Branch A can enroll a student for Branch B without confusion, or vice versa.
- **If No Branches Exist Yet:** The global bar displays `"No branches configured — create one in Setup"`, and payment/admission submission buttons are disabled with a clear prompt pointing to Setup.

### 1.2 Timezone Display & `datetime-local` Conversion (`Asia/Dhaka`)

- **All displayed timestamps** (enrolled at, payment received at, reversal time) are formatted in `Asia/Dhaka` (`UTC+6`) using `Intl.DateTimeFormat` with `timeZone: 'Asia/Dhaka'`, regardless of the cashier's OS/browser timezone.
- **`datetime-local` Input Rule:**
  - The optional payment time input (`YYYY-MM-DDTHH:mm`) is **always interpreted as `Asia/Dhaka` wall-clock time**, never the browser's local timezone.
  - Before calling `POST /students/{studentId}/payments`, the frontend explicitly parses the `YYYY-MM-DDTHH:mm` parts and subtracts 6 hours (`UTC+6` offset; Bangladesh has no DST) to produce an exact UTC ISO-8601 string (`...Z`).
  - Client check also warns if the entered Dhaka time is ahead of current Dhaka time, while the backend enforces the authoritative future-timestamp rejection (`400`).

### 1.3 Double-Click Protection & Idempotency Key Lifecycle

- **Pending Lock:** Clicking **Receive Payment** or **Confirm Reverse** immediately sets `isSubmitting = true` and disables the button (`Saving...` / `Reversing...`), preventing duplicate requests from rapid double-clicks.
- **Idempotency-Key Management:**
  - A fresh UUID v4 `Idempotency-Key` is generated when the user initiates a new logical payment or reversal attempt.
  - If the request fails due to a transient network/5xx error and the user clicks **Retry** with the exact same form values, the **same `Idempotency-Key`** is sent.
  - A new `Idempotency-Key` is generated only after the operation succeeds, is cancelled, or the user edits the payload (amount/time/reason).

### 1.4 Error Handling Standard (No Blank Pages)

- Global React Error Boundary prevents unhandled render exceptions from showing a blank screen.
- API error helper maps HTTP status codes and network failures into clear messages:
  - `422` (`PAYMENT_EXCEEDS_DUE`): `"Payment exceeds due."` (with current due shown)
  - `400`: `"Invalid input: <server message>"`
  - `409` (`PAYMENT_ALREADY_REVERSED`): `"This payment has already been reversed."`
  - `409` (`DUPLICATE_MOBILE` / `DUPLICATE_BRANCH`): Clear duplicate explanation
  - Network / Connection Refused / `5xx`: `"Server unavailable. Please check backend connection and try again."`

---

## 2. Screen Wireframes

### Screen 1: Setup (Admin)

**Purpose:** Create branches, create programs with courses, and update course fees.

```text
+---------------------------------------------------------------------------------------------------+
| SETUP (ADMIN)                                                                                     |
+---------------------------------------------------------------------------------------------------+
| [ 1. Branches ]                                                                                   |
|   Branch Name: [______________________]  Code (optional 2-digit): [__]   ( Create Branch )        |
|   +------+------------------------+                                                               |
|   | Code | Branch Name            |                                                               |
|   +------+------------------------+                                                               |
|   | 01   | Dhaka Main Branch      |                                                               |
|   | 02   | Chattogram Branch      |                                                               |
|   +------+------------------------+                                                               |
+---------------------------------------------------------------------------------------------------+
| [ 2. Create Program with Courses ]                                                                |
|   Program Name: [____________________________________________]                                    |
|   Courses:                                                                                        |
|     [ Course Name: Frontend   ]  [ Fee (BDT): 12000 ]  [Remove]                                   |
|     [ Course Name: Backend    ]  [ Fee (BDT): 15000 ]  [Remove]                                   |
|     ( + Add Course Row )                                              ( Create Program )          |
+---------------------------------------------------------------------------------------------------+
| [ 3. Existing Programs & Course Fees ]                                                            |
|   Program: Web Development - Spring 2027 Batch                                                    |
|   +----------+------------------+------------------+-------------------------------+              |
|   | Course   | Current Fee      | New Fee (BDT)    | Action                        |              |
|   +----------+------------------+------------------+-------------------------------+              |
|   | Frontend | 12,000 BDT       | [ 13500 ]        | ( Update Fee )                |              |
|   | Backend  | 15,000 BDT       | [ 15000 ]        | ( Update Fee )                |              |
|   +----------+------------------+------------------+-------------------------------+              |
|   Note: Updating a course fee applies to new admissions only; existing enrollments do not change. |
+---------------------------------------------------------------------------------------------------+
```

- **Primary Actions:** Create Branch (`POST /branches`), Create Program (`POST /programs`), Update Course Fee (`PATCH /courses/{courseId}`).
- **Validation:** Branch name required; optional branch code must be 2 digits (`00`–`99`). Program name required, >= 1 course, positive integer course fees, unique course names within program. Updated fee must be positive whole integer.
- **States:**
  - *Loading:* Skeleton/spinner while fetching `GET /branches` and `GET /programs`.
  - *Empty:* `"No branches created yet."` / `"No programs created yet."`
  - *Success:* Inline banner (`"Branch created (Code 01)"`, `"Program created"`, `"Course fee updated"`) + auto-refresh lists & top global branch dropdown.
  - *Error:* Inline field/banner error (`409` duplicate name/code, `422` 100-branch limit reached, `400` invalid fee, network unavailable).

---

### Screen 2: Admission

**Purpose:** Enroll a student at an explicit admission branch with a program, selected courses, and discount percentage, then display the persisted course-wise breakdown.

```text
+---------------------------------------------------------------------------------------------------+
| STUDENT ADMISSION                                                                                 |
+---------------------------------------------------------------------------------------------------+
| Student Name *:      [__________________________]                                                 |
| Mobile Number *:     [__________________________]                                                 |
| Admission Branch *:  [ Select Admission Branch v ]  (Separate from top cashier receiving branch)  |
| Program *:           [ Select Program          v ]                                                |
|                                                                                                   |
| Select Courses * (from selected program):                                                         |
|   [x] Frontend   (12,000 BDT)                                                                     |
|   [x] Backend    (15,000 BDT)                                                                     |
|   [ ] Database   ( 8,000 BDT)                                                                     |
|                                                                                                   |
| Discount Percent (%): [ 15.00 ]   (0 to 100, max 2 decimal places)                                |
|                                                                                                   |
| Live Estimate: Total Fee = 27,000 BDT | Est. Discount = 4,050 BDT | Est. Payable = 22,950 BDT     |
|                                                                                                   |
|                                                          ( Save Admission )                       |
+---------------------------------------------------------------------------------------------------+
| [ Admission Confirmation (Shown After Save) ]                                                     |
|   Student: Rahim Uddin (01711000001) | Admission Branch: Dhaka Main Branch | Program: Web Dev     |
|   +------------+-------------+------------+-------------+                                         |
|   | Course     | Course Fee  | Discount   | Payable     |                                         |
|   +------------+-------------+------------+-------------+                                         |
|   | Frontend   | 12,000 BDT  | 1,800 BDT  | 10,200 BDT  |                                         |
|   | Backend    | 15,000 BDT  | 2,250 BDT  | 12,750 BDT  |                                         |
|   +------------+-------------+------------+-------------+                                         |
|   | TOTAL      | 27,000 BDT  | 4,050 BDT  | 22,950 BDT  |  [ View Student Details -> ]            |
+---------------------------------------------------------------------------------------------------+
```

- **Primary Actions:** Save Admission (`POST /students`), navigate to Student Details (`View Student Details`).
- **Validation:** Name non-blank, mobile non-blank, admission branch selected, program selected, >= 1 course checked, `discountPercent` between `0` and `100` with at most 2 decimal places.
- **States:**
  - *Loading:* Loading indicator on branches/programs fetch; disabled submit button during `POST /students`.
  - *Empty:* If selected program has no courses or no programs exist, show prompt to configure in Setup.
  - *Success:* Displays server-returned authoritative course-wise fee, allocated discount, payable, total payable, and direct link to Student Details.
  - *Error:* Clear error banner (`409` duplicate mobile number, `400` validation error, server unavailable).

---

### Screen 3: Student List

**Purpose:** List all enrolled students with financial summary and search by name or mobile number.

```text
+---------------------------------------------------------------------------------------------------+
| STUDENTS                                                                                          |
+---------------------------------------------------------------------------------------------------+
| Search by name or mobile: [_______________________________]  ( Search )  ( Clear )                |
|                                                                                                   |
| +----+---------------+-------------+------------------+---------------+---------+---------+------+|
| | ID | Student Name  | Mobile      | Program          | Total Payable | Paid    | Due     | Act  ||
| +----+---------------+-------------+------------------+---------------+---------+---------+------+|
| |  1 | Rahim Uddin   | 01711000001 | Web Dev Spring27 | 22,950 BDT    | 10,000  | 12,950  | View ||
| |  2 | Karim Hasan   | 01811000002 | Web Dev Spring27 | 35,000 BDT    | 35,000  |      0  | View ||
| +----+---------------+-------------+------------------+---------------+---------+---------+------+|
+---------------------------------------------------------------------------------------------------+
```

- **Primary Actions:** Search (`GET /students?search=...`), Clear search, Open Student Details (`View` -> `/students/:id`).
- **States:**
  - *Loading:* Loading indicator on table while fetching.
  - *Empty:* `"No students found."` (or `"No students match '<query>'."`).
  - *Success:* Renders authoritative `totalPayable`, `totalPaid`, and `due` from backend.
  - *Error:* Error alert with retry button (`Server unavailable`).

---

### Screen 4: Student Details

**Purpose:** Full financial ledger for one student, receiving payments under the global cashier branch, and reversing mistaken payments with a mandatory reason.

```text
+---------------------------------------------------------------------------------------------------+
| STUDENT DETAILS — Rahim Uddin (01711000001)                                      [ <- Back ]      |
+---------------------------------------------------------------------------------------------------+
| Admission Branch: Dhaka Main Branch (01)  |  Program: Web Development - Spring 2027 Batch         |
| Enrolled At: 07 Dec 2026, 12:15 PM (Asia/Dhaka)                                                   |
|                                                                                                   |
| [ Financial Summary ]                                                                             |
|   Total Fee: 27,000 BDT | Discount (15%): 4,050 BDT | Total Payable: 22,950 BDT                   |
|   Total Paid: 10,000 BDT | Current Due: 12,950 BDT                                                |
|                                                                                                   |
| [ Course-Wise Snapshot ]                                                                          |
|   +------------+-------------+------------+-------------+                                         |
|   | Course     | Fee         | Discount   | Payable     |                                         |
|   +------------+-------------+------------+-------------+                                         |
|   | Frontend   | 12,000 BDT  | 1,800 BDT  | 10,200 BDT  |                                         |
|   | Backend    | 15,000 BDT  | 2,250 BDT  | 12,750 BDT  |                                         |
|   +------------+-------------+------------+-------------+                                         |
+---------------------------------------------------------------------------------------------------+
| [ Receive Payment ]                                                                               |
|   Receiving Branch (from top selector):  02 - Chattogram Branch                                   |
|   Amount (BDT) *:  [ 5000 ]    Payment Time (optional, Asia/Dhaka): [ 2026-12-07T13:10 ]          |
|   ( Leave payment time blank to use current server time )                ( Receive Payment )      |
+---------------------------------------------------------------------------------------------------+
| [ Payments ]                                                                                      |
|   +------------+--------------------+------------+------------+----------+----------------------+ |
|   | Receipt #  | Received At (BDT+) | Branch     | Amount     | Status   | Action               | |
|   +------------+--------------------+------------+------------+----------+----------------------+ |
|   | 0100000001 | 07 Dec 26, 1:00 PM | Dhaka Main |  5,000 BDT | Reversed | Reversed             | |
|   | 0200000001 | 07 Dec 26, 1:10 PM | Chattogram | 10,000 BDT | Active   | ( Reverse )          | |
|   +------------+--------------------+------------+------------+----------+----------------------+ |
|                                                                                                   |
|   [ Inline Reversal Prompt (when clicking Reverse on 0200000001) ]                                |
|     Reversal Reason *: [ Wrong amount entered by cashier ]   ( Confirm Reverse )  ( Cancel )      |
+---------------------------------------------------------------------------------------------------+
| [ Reversals ]                                                                                     |
|   +------------+--------------------+------------------+------------+---------------------------+ |
|   | Receipt #  | Reversed At        | Original Branch  | Amount     | Reason                    | |
|   +------------+--------------------+------------------+------------+---------------------------+ |
|   | 0100000001 | 07 Dec 26, 1:05 PM | Dhaka Main       |  5,000 BDT | Wrong amount entered      | |
|   +------------+--------------------+------------------+------------+---------------------------+ |
+---------------------------------------------------------------------------------------------------+
```

- **Primary Actions:**
  - Receive Payment (`POST /students/{studentId}/payments` with `branchId` from top global branch dropdown, `amount`, optional `receivedAt` converted from `Asia/Dhaka` to UTC, and `Idempotency-Key`).
  - Reverse Payment (`POST /payments/{paymentId}/reversal` with non-blank `reason` and `Idempotency-Key`).
- **Validation:**
  - Payment amount must be whole integer `> 0`.
  - If payment time is entered, converted from `Asia/Dhaka` to UTC; rejects future times cleanly.
  - Reversal reason cannot be empty or whitespace-only.
  - Disable payment form if `due === 0` (with `"Account fully paid — no due remaining"` notice, while backend still enforces `422` authoritatively).
- **Double-Click & Retry Safety:** Both submit buttons lock immediately on click and reuse the same `Idempotency-Key` on retry.
- **States:**
  - *Loading:* Spinner while fetching `GET /students/{studentId}`; button pending states during POSTs.
  - *Empty:* `"No payments recorded yet."` / `"No reversals recorded."`
  - *Success:* Displays issued receipt number (`Receipt 0200000001 issued`) or reversal confirmation, then immediately refreshes `GET /students/{studentId}`.
  - *Error:* Clear readable messages (`"Payment exceeds due."`, `"This payment has already been reversed."`, `"Server unavailable."`).

---

### Screen 5: Daily Collection

**Purpose:** End-of-day branch cash reconciliation report by branch and `Asia/Dhaka` business date.

```text
+---------------------------------------------------------------------------------------------------+
| DAILY COLLECTION REPORT (Asia/Dhaka)                                                              |
+---------------------------------------------------------------------------------------------------+
| Branch *: [ 01 - Dhaka Main Branch v ]    Date (Asia/Dhaka) *: [ 2026-12-07 ]   ( Load Report )   |
| (Defaults to top global branch and today's Asia/Dhaka date)                                       |
+---------------------------------------------------------------------------------------------------+
| [ Summary for Dhaka Main Branch — 2026-12-07 ]                                                    |
|   Total Collected: 15,000 BDT  |  Total Reversed: 5,000 BDT  |  Net Collection: 10,000 BDT        |
+---------------------------------------------------------------------------------------------------+
| [ Payments Received on 2026-12-07 ]                                                               |
|   +------------+--------------------+------------------+-------------+------------+               |
|   | Receipt #  | Received At        | Student          | Mobile      | Amount     |               |
|   +------------+--------------------+------------------+-------------+------------+               |
|   | 0100000001 | 07 Dec 26, 1:00 PM | Rahim Uddin      | 01711000001 |  5,000 BDT |               |
|   | 0100000002 | 07 Dec 26, 2:30 PM | Karim Hasan      | 01811000002 | 10,000 BDT |               |
|   +------------+--------------------+------------------+-------------+------------+               |
+---------------------------------------------------------------------------------------------------+
| [ Reversals Executed on 2026-12-07 (Original Branch = Dhaka Main) ]                               |
|   +------------+--------------------+------------------+------------+---------------------------+ |
|   | Receipt #  | Reversed At        | Student          | Amount     | Reason                    | |
|   +------------+--------------------+------------------+------------+---------------------------+ |
|   | 0100000001 | 07 Dec 26, 1:05 PM | Rahim Uddin      |  5,000 BDT | Wrong amount entered      | |
|   +------------+--------------------+------------------+------------+---------------------------+ |
+---------------------------------------------------------------------------------------------------+
```

- **Primary Actions:** Select branch (defaults to global branch), select `Asia/Dhaka` date (`YYYY-MM-DD`, defaults to today in `Asia/Dhaka`), load report (`GET /branches/{branchId}/collections?date=YYYY-MM-DD`).
- **States:**
  - *Loading:* Loading indicator while querying report.
  - *Empty:* `"No payments collected on this date."` / `"No reversals recorded on this date."` with `0 BDT` totals.
  - *Success:* Displays `totalCollected`, `totalReversed`, `netCollection`, and itemized payment/reversal tables.
  - *Error:* Invalid date format (`400`), branch not found (`404`), or `"Server unavailable."`

