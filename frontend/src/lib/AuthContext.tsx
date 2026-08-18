import { createContext, useContext, useState, type ReactNode } from "react";
import { api, setToken } from "./api";

interface AuthState {
  email: string | null;
  login: (email: string, password: string) => Promise<void>;
  register: (email: string, password: string) => Promise<void>;
  logout: () => void;
}

const AuthContext = createContext<AuthState | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [email, setEmail] = useState<string | null>(() => localStorage.getItem("stockflow_email"));

  async function login(email: string, password: string) {
    const res = await api.login(email, password);
    setToken(res.token);
    localStorage.setItem("stockflow_email", res.email);
    setEmail(res.email);
  }

  async function register(email: string, password: string) {
    const res = await api.register(email, password);
    setToken(res.token);
    localStorage.setItem("stockflow_email", res.email);
    setEmail(res.email);
  }

  function logout() {
    setToken(null);
    localStorage.removeItem("stockflow_email");
    setEmail(null);
  }

  return <AuthContext.Provider value={{ email, login, register, logout }}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth must be used within AuthProvider");
  return ctx;
}
