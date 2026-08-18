import { useEffect, useState, type FormEvent } from "react";
import { api, ApiError, type Product, type Notification } from "../lib/api";
import { useAuth } from "../lib/AuthContext";

export function DashboardPage() {
  const { email, logout } = useAuth();
  const [products, setProducts] = useState<Product[]>([]);
  const [notifications, setNotifications] = useState<Notification[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  async function refresh() {
    try {
      const [p, n] = await Promise.all([api.listProducts(), api.listNotifications()]);
      setProducts(p);
      setNotifications(n);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Failed to load data.");
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    refresh();
    const interval = setInterval(refresh, 5000); // poll — proves the worker's writes show up live
    return () => clearInterval(interval);
  }, []);

  return (
    <div className="min-h-screen bg-neutral-950 text-neutral-100">
      <header className="border-b border-neutral-800 px-6 py-4 flex items-center justify-between">
        <h1 className="text-lg font-semibold">StockFlow</h1>
        <div className="flex items-center gap-4 text-sm text-neutral-400">
          <span>{email}</span>
          <button onClick={logout} className="text-neutral-500 hover:text-neutral-200 underline">
            Sign out
          </button>
        </div>
      </header>

      <main className="max-w-5xl mx-auto px-6 py-8 grid grid-cols-1 lg:grid-cols-3 gap-8">
        <div className="lg:col-span-2 space-y-8">
          <CreateProductForm onCreated={refresh} />
          <ProductList products={products} loading={loading} error={error} onChanged={refresh} />
        </div>
        <NotificationsPanel notifications={notifications} />
      </main>
    </div>
  );
}

function CreateProductForm({ onCreated }: { onCreated: () => void }) {
  const [sku, setSku] = useState("");
  const [name, setName] = useState("");
  const [quantity, setQuantity] = useState(0);
  const [price, setPrice] = useState(0);
  const [threshold, setThreshold] = useState(5);
  const [error, setError] = useState<string | null>(null);
  const [open, setOpen] = useState(false);

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    try {
      await api.createProduct({ sku, name, quantity, price, lowStockThreshold: threshold });
      setSku("");
      setName("");
      setQuantity(0);
      setPrice(0);
      setThreshold(5);
      setOpen(false);
      onCreated();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Failed to create product.");
    }
  }

  if (!open) {
    return (
      <button
        onClick={() => setOpen(true)}
        className="rounded-md border border-neutral-800 px-4 py-2 text-sm text-neutral-300 hover:bg-neutral-900"
      >
        + New product
      </button>
    );
  }

  return (
    <form onSubmit={onSubmit} className="rounded-lg border border-neutral-800 p-4 space-y-3 bg-neutral-900/40">
      <h2 className="text-sm font-medium text-neutral-300">New product</h2>
      <div className="grid grid-cols-2 gap-3">
        <Field label="SKU">
          <input required value={sku} onChange={(e) => setSku(e.target.value)} className={inputCls} />
        </Field>
        <Field label="Name">
          <input required value={name} onChange={(e) => setName(e.target.value)} className={inputCls} />
        </Field>
        <Field label="Initial quantity">
          <input
            type="number"
            min={0}
            value={quantity}
            onChange={(e) => setQuantity(Number(e.target.value))}
            className={inputCls}
          />
        </Field>
        <Field label="Price">
          <input
            type="number"
            min={0}
            step="0.01"
            value={price}
            onChange={(e) => setPrice(Number(e.target.value))}
            className={inputCls}
          />
        </Field>
        <Field label="Low stock threshold">
          <input
            type="number"
            min={0}
            value={threshold}
            onChange={(e) => setThreshold(Number(e.target.value))}
            className={inputCls}
          />
        </Field>
      </div>
      {error && <p className="text-sm text-red-400">{error}</p>}
      <div className="flex gap-2">
        <button type="submit" className="rounded-md bg-neutral-100 text-neutral-900 px-4 py-1.5 text-sm font-medium">
          Create
        </button>
        <button
          type="button"
          onClick={() => setOpen(false)}
          className="rounded-md border border-neutral-800 px-4 py-1.5 text-sm text-neutral-400"
        >
          Cancel
        </button>
      </div>
    </form>
  );
}

function Field({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <label className="block">
      <span className="block text-xs uppercase tracking-wide text-neutral-500 mb-1">{label}</span>
      {children}
    </label>
  );
}

const inputCls =
  "w-full rounded-md bg-neutral-950 border border-neutral-800 px-2.5 py-1.5 text-sm text-neutral-100 focus:outline-none focus:border-neutral-500";

function ProductList({
  products,
  loading,
  error,
  onChanged,
}: {
  products: Product[];
  loading: boolean;
  error: string | null;
  onChanged: () => void;
}) {
  const [openMovementFor, setOpenMovementFor] = useState<string | null>(null);

  if (loading) return <p className="text-neutral-500 text-sm">Loading products...</p>;
  if (error) return <p className="text-red-400 text-sm">{error}</p>;
  if (products.length === 0) return <p className="text-neutral-500 text-sm">No products yet.</p>;

  return (
    <div className="space-y-2">
      {products.map((p) => (
        <div key={p.id} className="rounded-lg border border-neutral-800 p-4">
          <div className="flex items-center justify-between">
            <div>
              <p className="font-medium">{p.name}</p>
              <p className="text-xs text-neutral-500">
                {p.sku} · ${p.price.toFixed(2)} · threshold {p.lowStockThreshold}
              </p>
            </div>
            <div className="text-right">
              <p
                className={`text-lg font-semibold ${p.quantity <= p.lowStockThreshold ? "text-amber-400" : "text-neutral-100"}`}
              >
                {p.quantity}
              </p>
              <button
                onClick={() => setOpenMovementFor(openMovementFor === p.id ? null : p.id)}
                className="text-xs text-neutral-500 hover:text-neutral-200 underline"
              >
                Record movement
              </button>
            </div>
          </div>
          {openMovementFor === p.id && (
            <MovementForm
              product={p}
              onDone={() => {
                setOpenMovementFor(null);
                onChanged();
              }}
            />
          )}
        </div>
      ))}
    </div>
  );
}

function MovementForm({ product, onDone }: { product: Product; onDone: () => void }) {
  const [type, setType] = useState<"In" | "Out">("In");
  const [quantity, setQuantity] = useState(1);
  const [note, setNote] = useState("");
  const [error, setError] = useState<string | null>(null);

  async function onSubmit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    try {
      await api.createMovement(product.id, type, quantity, note);
      onDone();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : "Failed to record movement.");
    }
  }

  return (
    <form onSubmit={onSubmit} className="mt-3 pt-3 border-t border-neutral-800 flex flex-wrap items-end gap-3">
      <label className="text-sm">
        <span className="block text-xs uppercase tracking-wide text-neutral-500 mb-1">Type</span>
        <select value={type} onChange={(e) => setType(e.target.value as "In" | "Out")} className={inputCls}>
          <option value="In">In (restock)</option>
          <option value="Out">Out (sale/removal)</option>
        </select>
      </label>
      <label className="text-sm">
        <span className="block text-xs uppercase tracking-wide text-neutral-500 mb-1">Quantity</span>
        <input
          type="number"
          min={1}
          value={quantity}
          onChange={(e) => setQuantity(Number(e.target.value))}
          className={inputCls}
        />
      </label>
      <label className="text-sm flex-1 min-w-[140px]">
        <span className="block text-xs uppercase tracking-wide text-neutral-500 mb-1">Note (optional)</span>
        <input value={note} onChange={(e) => setNote(e.target.value)} className={inputCls} />
      </label>
      <button type="submit" className="rounded-md bg-neutral-100 text-neutral-900 px-4 py-1.5 text-sm font-medium">
        Save
      </button>
      {error && <p className="text-sm text-red-400 w-full">{error}</p>}
    </form>
  );
}

function NotificationsPanel({ notifications }: { notifications: Notification[] }) {
  return (
    <aside className="rounded-lg border border-neutral-800 p-4 h-fit">
      <h2 className="text-sm font-medium text-neutral-300 mb-1">Low-stock alerts</h2>
      <p className="text-xs text-neutral-600 mb-3">
        Written by StockFlow.Worker after consuming a LowStockThresholdReached event from RabbitMQ.
      </p>
      {notifications.length === 0 ? (
        <p className="text-sm text-neutral-500">No alerts yet.</p>
      ) : (
        <ul className="space-y-3">
          {notifications.map((n) => (
            <li key={n.id} className="text-sm border-l-2 border-amber-500 pl-3">
              <p className="text-neutral-200">{n.message}</p>
              <p className="text-xs text-neutral-600">{new Date(n.createdAt).toLocaleString()}</p>
            </li>
          ))}
        </ul>
      )}
    </aside>
  );
}
