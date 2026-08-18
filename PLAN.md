# PLAN.md — StockFlow

## Purpose

An infra-first study repo. The point is wiring **Kubernetes + RabbitMQ + a frontend +
auth + PostgreSQL** together as a real, deployable-shaped system — the same way
`AuthStudy` studies auth-flow proxying and `LogisticSaaS` studies a bigger domain model.
The domain here (product/stock inventory) is deliberately trivial (YAGNI) so the
interesting work stays in the infrastructure, not the business logic.

## Architecture decisions

- **.NET 10 minimal APIs, not controllers.** Matches house style (`AuthStudy`'s `bff`,
  `roles`, `products` are all minimal-API). Two processes: `StockFlow.Api` (HTTP,
  Postgres reads/writes, publishes events) and `StockFlow.Worker` (a
  `BackgroundService` that only consumes RabbitMQ and writes notifications). This is
  the natural split for proving pub/sub actually crosses a process boundary — a
  single-process "consumer" running in the same app wouldn't demonstrate anything a
  docker-compose diagram couldn't already claim.
- **Own JWT auth, not Authentik.** `AuthStudy` already studies OIDC/Flow-Executor-proxy
  auth in depth; re-running that here would dilute this repo's actual subject
  (RabbitMQ + k8s). A `Users` table + BCrypt + HS256 JWT is enough to gate the API with
  *real* auth (not a stub) without duplicating that study.
- **EF Core + Npgsql, migrations applied on boot.** Convenient for a study repo's inner
  loop (`docker compose up` just works, no separate migration step to remember). Called
  out explicitly in the code and in "Known rough edges" below as not how you'd run this
  in production.
- **Topic exchange (`stockflow.stock-events`), not a queue-per-event fanout.** Every
  stock movement publishes `stock.level.changed`; movements that cross the low-stock
  threshold *additionally* publish `stock.low-threshold`. Only one queue exists today
  (`stockflow.low-stock-alerts`, bound to the low-threshold routing key) because only
  one real consumer is needed to prove the pattern — but the topic exchange means adding
  a second consumer (e.g. an audit-log service bound to `stock.#`) is a queue + binding,
  not a producer change. That extensibility is the actual point of using a topic
  exchange over a direct queue.
- **The notifications table is owned by the Api project's migrations; the Worker writes
  into it with its own lightweight, migration-less `DbContext`.** This keeps a single
  source of schema truth while still proving the Worker is a genuinely separate service
  with its own Postgres connection, not just "the Api project with a different
  entrypoint."
- **Best-effort publish, not an outbox.** The stock movement commits to Postgres first;
  the RabbitMQ publish happens after, in a try/catch that logs but doesn't roll back the
  write. This is called out explicitly as a known gap — a production system would use
  the transactional outbox pattern (write the event to an `Outbox` table in the same
  DB transaction, a relay process publishes it) so a broker outage can never silently
  drop an event. Implementing the outbox was judged out of scope for what this repo is
  trying to teach (RabbitMQ + k8s wiring, not exactly-once delivery patterns).
- **React (Vite) + Tailwind v4, dark/minimal.** Matches this user's other frontends'
  aesthetic without over-investing in design polish — functional correctness (login
  works, the low-stock panel actually updates) was prioritized over visual design.
- **Kubernetes: plain manifests + Kustomize, not Helm.** A study repo whose whole point
  is "read the YAML and understand what's deployed" benefits more from readable,
  un-templated manifests than a parameterized chart. `kustomize build` / `kubectl apply
  --dry-run` are the validation path (see "What was verified" below).

## What's in scope

1. `StockFlow.Api` — products, stock movements, JWT auth, RabbitMQ publisher.
2. `StockFlow.Worker` — RabbitMQ consumer, low-stock notifications.
3. `StockFlow.Shared` — event contracts (`StockLevelChanged`, `LowStockThresholdReached`)
   and RabbitMQ topology constants shared by both processes.
4. React/Vite/Tailwind frontend — login/register, product list + create form, stock
   movement form, a live-polling low-stock alert panel.
5. `docker-compose.yml` — the fast inner loop (Postgres, RabbitMQ, Api, Worker,
   frontend), each with its own Dockerfile.
6. `k8s/base/` — Kustomize base: namespace, Secret, Postgres (PVC + Deployment +
   Service), RabbitMQ, Api, Worker, frontend (+ NodePort for `kind`/`minikube` access).

## Explicit scope boundaries (deliberately left out)

- **No outbox / exactly-once delivery.** See above — the publish is best-effort.
- **No refresh tokens.** JWTs are 2-hour access tokens only; re-login after expiry.
- **No RBAC/roles beyond "logged in or not."** Every authenticated user can see and
  mutate every product — there's no per-user/tenant scoping, unlike `AuthStudy`'s
  team-permission model, because that's not this repo's subject.
- **No HTTPS locally**, no rate limiting, no dead-letter queue for the low-stock
  consumer (a poison message currently just requeues forever — acceptable for a study
  repo, called out as a gap).
- **No Helm chart.** Kustomize base only; overlays (dev/prod) were judged unnecessary
  for a repo with one real target environment (local `kind`).
- **No live Ingress/TLS in k8s** — the frontend is reached via a NodePort for local
  study purposes, not an Ingress controller + cert-manager stack.
- **Domain stays CRUD-plus-events on purpose**: no batch imports, no multi-warehouse
  stock, no supplier/purchase-order flow — just products + in/out movements, enough to
  prove the event actually round-trips through the broker.

## What was verified vs. only validated statically

See the README's "Verification" section for the full, current record.
