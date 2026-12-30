"use client";

import React, { createContext, useContext, useEffect, useState } from "react";
import { useRouter, usePathname } from "next/navigation";
import { apiClient } from "./api";
import type { UserProfile } from "./types";

interface AuthContextValue {
  user: UserProfile | null;
  loading: boolean;
  login: (email: string, password: string) => Promise<void>;
  logout: () => void;
}

const AuthContext = createContext<AuthContextValue | undefined>(undefined);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [user, setUser] = useState<UserProfile | null>(null);
  const [loading, setLoading] = useState(() =>
    typeof window !== "undefined" && Boolean(localStorage.getItem("sc_intel_token"))
  );
  const router = useRouter();
  const pathname = usePathname();

  useEffect(() => {
    const token = typeof window !== "undefined" ? localStorage.getItem("sc_intel_token") : null;
    if (!token) {
      if (pathname !== "/login") {
        router.replace("/login");
      }
      return;
    }

    apiClient
      .me()
      .then((profile) => {
        setUser(profile);
      })
      .catch(() => {
        localStorage.removeItem("sc_intel_token");
        setUser(null);
        if (pathname !== "/login") {
          router.replace("/login");
        }
      })
      .finally(() => setLoading(false));
  }, [pathname, router]);

  const login = async (email: string, password: string) => {
    const res = await apiClient.login(email, password);
    localStorage.setItem("sc_intel_token", res.accessToken);
    setUser(res.user);
    router.replace("/");
  };

  const logout = () => {
    localStorage.removeItem("sc_intel_token");
    setUser(null);
    router.replace("/login");
  };

  return (
    <AuthContext.Provider value={{ user, loading, login, logout }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth must be used inside AuthProvider");
  return ctx;
}
