# StockFlow

A study repo for wiring **Kubernetes, RabbitMQ, PostgreSQL, JWT auth, and a React
frontend** together into one real, deployable-shaped stack. The domain (products +
stock movements) is deliberately trivial — see [PLAN.md](./PLAN.md) for why — the point
here is the infrastructure, not the inventory management.

## Architecture

- `postgres` — app data: `Users`, `Products`, `StockMovements`, `Notifications`.
- `rabbitmq` — a topic exchange (`stockflow.stock-events`) that every stock movement
  publishes to, plus one durable queue (`stockflow.low-stock-alerts`) bound to the
  low-threshold routing key.
- `api` (`StockFlow.Api`, .NET 10 minimal API) — JWT auth (register/login), Products
  CRUD, stock-movement recording, and the publisher side of RabbitMQ. Applies EF Core
  migrations on boot.
- `worker` (`StockFlow.Worker`, .NET 10 `BackgroundService`) — the real consumer: binds
  to `stockflow.low-stock-alerts`, and for every `LowStockThresholdReached` event writes
  a row into `Notifications` and logs an alert.
- `frontend` (React + Vite + Tailwind) — login/register, product list + create form,
  stock movement form, and a live-polling low-stock alert panel that proves the
  worker's writes actually show up.

```mermaid
flowchart TB
    Browser["🌐 Browser (user)"]
    FE["frontend :5173\nlogin · products · stock movements"]

    subgraph Backend[".NET 10"]
        Api["api :8080\nAuth · Products · Movements · publishes events"]
        Worker["worker\nconsumes low-stock events → notifications"]
    end

    PG[("postgres\nUsers · Products · StockMovements · Notifications")]

    subgraph MQ["RabbitMQ"]
        Exchange{{"stockflow.stock-events\n(topic exchange)"}}
        Queue[["stockflow.low-stock-alerts\n(durable queue)"]]
    end

    Browser --> FE
    FE -->|"REST + Bearer JWT"| Api
    Api --> PG
    Api -->|"publish: stock.level.changed\nstock.low-threshold"| Exchange
    Exchange -->|"bound: stock.low-threshold"| Queue
    Queue --> Worker
    Worker --> PG
```

## Stock event flow — RabbitMQ pub/sub end-to-end

```mermaid
sequenceDiagram
    actor U as User (browser)
    participant FE as frontend
    participant Api as api
    participant PG as postgres
    participant MQ as RabbitMQ (topic exchange)
    participant W as worker

    U->>FE: records a stock movement (Out, qty 7)
    FE->>Api: POST /api/products/{id}/movements (Bearer JWT)
    Api->>PG: update Product.Quantity, insert StockMovement
    PG-->>Api: committed

    Api->>MQ: publish "stock.level.changed" (StockLevelChanged)
    alt resulting quantity <= LowStockThreshold
        Api->>MQ: publish "stock.low-threshold" (LowStockThresholdReached)
    end
    Api-->>FE: 201 Created { resultingQuantity }

    MQ->>W: deliver to stockflow.low-stock-alerts (bound to stock.low-threshold)
    W->>PG: insert Notification
    W->>W: log "LOW STOCK ALERT: ..."
    W-->>MQ: ack

    FE->>Api: GET /api/notifications (polls every 5s)
    Api->>PG: query Notifications
    Api-->>FE: [{ message, createdAt, ... }]
    FE-->>U: alert panel updates
```

## Data model

```mermaid
erDiagram
    USER {
        guid Id PK
        string Email
        string PasswordHash
        datetimeoffset CreatedAt
    }
    PRODUCT ||--o{ STOCK_MOVEMENT : has
    PRODUCT {
        guid Id PK
        string Sku
        string Name
        int Quantity
        decimal Price
        int LowStockThreshold
    }
    STOCK_MOVEMENT {
        guid Id PK
        guid ProductId FK
        string Type "In | Out"
        int Quantity
        string Note
        datetimeoffset CreatedAt
    }
    NOTIFICATION {
        guid Id PK
        guid ProductId
        string Sku
        string Message
        datetimeoffset CreatedAt
    }
```

`Notification` has no FK to `Product` — it's written by a different service
(`StockFlow.Worker`) than the one that owns `Product`, deliberately, to keep the two
processes' database access honest (see [PLAN.md](./PLAN.md)).

## Running locally — docker compose (primary, verified path)

```bash
cp .env.example .env
docker compose up --build
```

This starts Postgres (`:5433`), RabbitMQ + management UI (`:5673` / `:15672`), the API
(`:5090`), the worker (no exposed port — it only consumes), and the frontend (`:5173`).
Ports were chosen to avoid colliding with sibling repos' default ports (`5432`, `5672`,
`5080`, ...) that may already be running on the same machine.

1. Open `http://localhost:5173`, register an account, sign in.
2. Create a product (SKU, name, initial quantity, price, low-stock threshold).
3. Record an "Out" movement large enough to drop the quantity at/below the threshold.
4. Watch the "Low-stock alerts" panel on the right — it polls `/api/notifications` every
   5 seconds and will show the alert once `StockFlow.Worker` has consumed the event and
   written it.

RabbitMQ's management UI (`http://localhost:15672`, user/pass from `.env`, default
`stockflow`/`stockflow`) lets you watch the `stockflow.stock-events` exchange and the
`stockflow.low-stock-alerts` queue directly.

## Running on Kubernetes

Manifests live in `k8s/base/` (plain YAML + Kustomize, no Helm — see
[PLAN.md](./PLAN.md) for why). To deploy into an existing `kind`/`minikube`/Docker
Desktop Kubernetes cluster:

```bash
# Build local images first (kind needs `kind load docker-image`; Docker Desktop's
# built-in Kubernetes can use the local Docker daemon's images directly)
docker build -t stockflow-api:local -f src/StockFlow.Api/Dockerfile .
docker build -t stockflow-worker:local -f src/StockFlow.Worker/Dockerfile .
docker build -t stockflow-frontend:local ./frontend

MSYS_NO_PATHCONV=1 kubectl apply -k k8s/base
kubectl -n stockflow get pods -w

# Frontend is exposed via NodePort 30080
kubectl -n stockflow get svc frontend-nodeport
```

## Verification — what was actually checked

**docker compose stack — verified live, end-to-end:**
- `docker compose build` and `docker compose up` succeed; all 5 containers reach
  `healthy`/running state.
- API applies EF Core migrations on boot and serves `/health`.
- `POST /api/auth/register` issues a JWT; `POST /api/auth/login` verifies BCrypt hash
  and issues a JWT.
- `POST /api/products` (authenticated) creates a product.
- `POST /api/products/{id}/movements` (authenticated) records an "Out" movement,
  updates `Product.Quantity`, and — confirmed via the API's own logs and the resulting
  `/api/notifications` response — publishes both `stock.level.changed` and
  `stock.low-threshold` to RabbitMQ when the movement crosses the threshold.
- `StockFlow.Worker`'s logs show it connecting to RabbitMQ, consuming the
  `stock.low-threshold` event, and logging `LOW STOCK ALERT: ...`.
- `GET /api/notifications` returns the row the worker wrote — the full loop (API →
  Postgres → RabbitMQ → Worker → Postgres → API → frontend) is confirmed working, not
  just individually plausible.
- Frontend loads cleanly (no console errors), renders the login form, and successfully
  logs in against the API from the browser's own origin (confirms CORS is wired
  correctly, not just that curl works).

**Kubernetes — validated statically, not deployed live:**
- `kubectl kustomize k8s/base` builds cleanly.
- `kubectl apply --dry-run=client -f <built manifests>` succeeds for every resource
  (namespace, Secret, 2 PVC/Deployment/Service sets for Postgres/RabbitMQ, Api/Worker
  Deployments, frontend Deployment + ClusterIP + NodePort Services).
- **Why not deployed live**: this machine's `docker-desktop` kubectl context already
  runs an active shared cluster (a `k6-operator` + `kube-prometheus-stack` monitoring
  stack used by other projects). Per this task's own guidance to not contend for
  cluster resources other repos might be using, and given docker-compose already gives
  a fully verified live path, deploying StockFlow's five extra pods into that shared
  cluster was judged an unnecessary risk rather than a required step. The manifests are
  ready to `kubectl apply -k k8s/base` in a dedicated cluster whenever needed.

## Known rough edges (learning project, not production-ready)

- **No transactional outbox.** A stock movement commits to Postgres first; the RabbitMQ
  publish is best-effort in a try/catch afterward. A broker outage means the inventory
  change is durable but the event is silently dropped — logged, not retried. A
  production system would write to an `Outbox` table in the same DB transaction and
  have a relay process publish from there.
- **No dead-letter queue.** If `StockFlow.Worker` throws while processing a message, it
  `nack`s with `requeue: true` — a permanently malformed message would loop forever
  instead of landing in a DLQ.
- **JWTs don't refresh.** 2-hour access tokens, no refresh token — re-login once
  expired.
- **No per-user data scoping.** Every authenticated user sees and can mutate every
  product; there's no tenant/ownership model (deliberately — see PLAN.md; `AuthStudy`
  is where that's studied).
- **EF Core migrations run on API boot**, not as a separate release step — convenient
  for this repo's inner loop, not how you'd run it in production.
- **No HTTPS locally**, no Ingress/TLS in the k8s manifests — NodePort only.
- **Secrets committed in `k8s/base/secrets.yaml` as plaintext `stringData`** for a
  one-command `kubectl apply` in a study repo. Never do this for anything real — use
  sealed-secrets / external-secrets / a vault instead.
