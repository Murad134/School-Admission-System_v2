# Student Fee & Due Ledger

Take-home assignment for **Onnorokom Projukti Limited** — a multi-branch student enrollment, fee calculation, installment payment, receipt sequencing, payment reversal, and daily cash reconciliation system.

## Technology Stack

- **Backend:** C# / ASP.NET Core Web API (.NET 8, modular monolith)
- **ORM & Database:** Entity Framework Core + Npgsql (PostgreSQL 16)
- **Cache:** Redis 7 (`StackExchange.Redis`, reference-data cache-aside with PostgreSQL fallback)
- **Frontend:** React 18, TypeScript, Vite, Tailwind CSS, Axios, TanStack Query, React Hook Form, Zod
- **Testing:** xUnit
- **Containers:** Docker & Docker Compose (PostgreSQL + Redis)

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/) (or newer .NET SDK with roll-forward support)
- [Node.js 20+](https://nodejs.org/) and npm
- [Docker Desktop / Docker Engine](https://www.docker.com/) with Docker Compose

## Initial Setup

1. Copy `.env.example` to `.env` at the repository root (optional for default local ports; adjust if needed):
   ```bash
   cp .env.example .env
   ```
2. Install frontend dependencies:
   ```bash
   cd frontend
   npm install
   ```

## Running Infrastructure (PostgreSQL & Redis)

Start PostgreSQL and Redis in Docker:

```bash
docker compose up -d
```

Check container status:

```bash
docker compose ps
```

## Running the Backend (`http://localhost:8080`)

From the repository root:

```bash
dotnet build backend/StudentFeeLedger.sln
dotnet run --project backend/StudentFeeLedger.Api
```

- **Health Check:** `http://localhost:8080/health`
- **Swagger UI:** `http://localhost:8080/swagger`

## Running the Frontend (`http://localhost:5173`)

From `frontend/`:

```bash
npm run dev
```

Build frontend for production:

```bash
npm run build
```

## Running Tests

```bash
dotnet test backend/StudentFeeLedger.sln
```

## Documentation

- [Architecture & Sequence Diagrams](docs/ARCHITECTURE.md)
- [Database Schema & Discount Algorithm](docs/DATABASE.md)
- [API Contract (11 Required Endpoints)](docs/API_CONTRACT.md)
- [UI Wireframes & Flows](docs/UI_FLOWS.md)
