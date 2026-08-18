const API_BASE = import.meta.env.VITE_API_BASE_URL ?? "http://localhost:5090";

export class ApiError extends Error {
  status: number;
  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

function getToken(): string | null {
  return localStorage.getItem("stockflow_token");
}

export function setToken(token: string | null) {
  if (token) localStorage.setItem("stockflow_token", token);
  else localStorage.removeItem("stockflow_token");
}

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  const token = getToken();
  const headers: Record<string, string> = {
    "Content-Type": "application/json",
    ...(options.headers as Record<string, string> | undefined),
  };
  if (token) headers.Authorization = `Bearer ${token}`;

  const res = await fetch(`${API_BASE}${path}`, { ...options, headers });

  if (!res.ok) {
    let message = res.statusText;
    try {
      const body = await res.json();
      message = body.error ?? message;
    } catch {
      /* ignore */
    }
    throw new ApiError(res.status, message);
  }

  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

export interface AuthResponse {
  token: string;
  email: string;
}

export interface Product {
  id: string;
  sku: string;
  name: string;
  quantity: number;
  price: number;
  lowStockThreshold: number;
}

export interface Movement {
  id: string;
  productId: string;
  type: "In" | "Out";
  quantity: number;
  note: string | null;
  createdAt: string;
  resultingQuantity: number;
}

export interface Notification {
  id: string;
  productId: string;
  sku: string;
  message: string;
  createdAt: string;
}

export const api = {
  register: (email: string, password: string) =>
    request<AuthResponse>("/api/auth/register", { method: "POST", body: JSON.stringify({ email, password }) }),
  login: (email: string, password: string) =>
    request<AuthResponse>("/api/auth/login", { method: "POST", body: JSON.stringify({ email, password }) }),
  listProducts: () => request<Product[]>("/api/products"),
  createProduct: (p: Omit<Product, "id">) =>
    request<Product>("/api/products", { method: "POST", body: JSON.stringify(p) }),
  listMovements: (productId: string) => request<Movement[]>(`/api/products/${productId}/movements`),
  createMovement: (productId: string, type: "In" | "Out", quantity: number, note?: string) =>
    request<Movement>(`/api/products/${productId}/movements`, {
      method: "POST",
      body: JSON.stringify({ type, quantity, note: note || null }),
    }),
  listNotifications: () => request<Notification[]>("/api/notifications"),
};
