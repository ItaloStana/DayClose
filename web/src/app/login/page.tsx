"use client";

import { daycloseApi, setToken } from "@/lib/api";
import { useRouter } from "next/navigation";
import { useState } from "react";

export default function LoginPage() {
  const router = useRouter();
  const [user, setUser] = useState("italo");
  const [pass, setPass] = useState("");
  const [err, setErr] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setLoading(true);
    setErr(null);
    try {
      const { token } = await daycloseApi.login(user, pass);
      setToken(token);
      router.push("/");
    } catch {
      setErr("Usuário ou senha inválidos");
    } finally {
      setLoading(false);
    }
  }

  return (
    <main className="min-h-screen flex items-center justify-center bg-[#F9FAFB] p-6">
      <form
        onSubmit={submit}
        className="w-full max-w-md rounded-3xl border border-violet-100 bg-white p-8 shadow-xl shadow-violet-100/40"
      >
        <div className="flex items-center gap-3 mb-8">
          <div className="w-10 h-10 rounded-xl bg-gradient-to-br from-[#7C3AED] to-[#4A148C]" />
          <div>
            <p className="font-extrabold text-xl text-[#1E1B4B]">DayClose</p>
            <p className="text-xs text-gray-400 font-semibold">Ponto · ADO · SharePoint</p>
          </div>
        </div>
        <label className="block text-sm font-semibold text-gray-500 mb-4">
          Usuário
          <input
            className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold"
            value={user}
            onChange={(e) => setUser(e.target.value)}
            autoComplete="username"
          />
        </label>
        <label className="block text-sm font-semibold text-gray-500 mb-6">
          Senha
          <input
            type="password"
            className="mt-1 w-full rounded-xl border border-gray-200 px-3 py-2 font-bold"
            value={pass}
            onChange={(e) => setPass(e.target.value)}
            autoComplete="current-password"
          />
        </label>
        {err && <p className="text-red-600 text-sm mb-4 font-semibold">{err}</p>}
        <button
          type="submit"
          disabled={loading}
          className="w-full rounded-2xl bg-[#7C3AED] text-white font-black py-3 hover:bg-[#6D28D9] disabled:opacity-50"
        >
          {loading ? "Entrando…" : "Entrar"}
        </button>
      </form>
    </main>
  );
}