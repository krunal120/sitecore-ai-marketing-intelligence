"use client";

import React, { useEffect, useState, useRef } from "react";
import {
  Sparkles,
  Send,
  Plus,
  MessageSquare,
  Trash2,
  Lightbulb,
  CheckCircle2,
  Database,
  AlertCircle,
} from "lucide-react";
import {
  ResponsiveContainer,
  BarChart,
  Bar,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
} from "recharts";
import { apiClient } from "@/lib/api";
import type {
  AIConversationMessage,
  AIConversationSummary,
  AIStructuredResponse,
} from "@/lib/types";

const SUGGESTED_QUESTIONS = [
  "Which pages have high traffic but low engagement during the last 30 days?",
  "Which campaigns generated the most conversions?",
  "Compare the performance of the last 30 days with the previous 30 days.",
  "Analyze my website performance and tell me what I should improve this month.",
];

function AssistantResultCard({ res }: { res: AIStructuredResponse }) {
  return (
    <div className="space-y-4">
      <p className="text-sm leading-relaxed text-slate-800 dark:text-slate-200">{res.answer}</p>

      {res.visualization && res.visualization.data.length > 0 && (
        <div className="rounded-xl border border-slate-200 dark:border-slate-700 bg-slate-50/70 dark:bg-slate-950/60 p-4">
          <div className="text-xs font-semibold text-slate-700 dark:text-slate-300 mb-3">
            {res.visualization.title}
          </div>
          <div className="h-56 w-full">
            <ResponsiveContainer width="100%" height="100%">
              <BarChart data={res.visualization.data}>
                <CartesianGrid strokeDasharray="3 3" stroke="#e2e8f0" vertical={false} />
                <XAxis dataKey={res.visualization.xKey} tick={{ fontSize: 11 }} axisLine={false} tickLine={false} />
                <YAxis tick={{ fontSize: 11 }} axisLine={false} tickLine={false} />
                <Tooltip contentStyle={{ borderRadius: "0.75rem", fontSize: "12px" }} />
                <Bar dataKey={res.visualization.yKey} fill="#4f46e5" radius={[6, 6, 0, 0]} />
              </BarChart>
            </ResponsiveContainer>
          </div>
        </div>
      )}

      {res.insights.length > 0 && (
        <div className="rounded-xl bg-indigo-50/70 dark:bg-indigo-950/40 border border-indigo-100 dark:border-indigo-900 p-3.5">
          <div className="flex items-center gap-1.5 text-xs font-semibold text-indigo-800 dark:text-indigo-300 mb-2">
            <Lightbulb className="h-3.5 w-3.5" /> Key Insights
          </div>
          <ul className="space-y-1 text-xs text-slate-700 dark:text-slate-300 list-disc pl-4">
            {res.insights.map((ins, i) => (
              <li key={i}>{ins}</li>
            ))}
          </ul>
        </div>
      )}

      {res.recommendations.length > 0 && (
        <div className="rounded-xl bg-emerald-50/70 dark:bg-emerald-950/40 border border-emerald-100 dark:border-emerald-900 p-3.5">
          <div className="flex items-center gap-1.5 text-xs font-semibold text-emerald-800 dark:text-emerald-300 mb-2">
            <CheckCircle2 className="h-3.5 w-3.5" /> Recommended Actions
          </div>
          <ul className="space-y-1 text-xs text-slate-700 dark:text-slate-300 list-disc pl-4">
            {res.recommendations.map((rec, i) => (
              <li key={i}>{rec}</li>
            ))}
          </ul>
        </div>
      )}

      <div className="flex flex-wrap items-center gap-2 pt-1 text-[11px] text-slate-500 dark:text-slate-400">
        <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded bg-slate-100 dark:bg-slate-800">
          <Database className="h-3 w-3" /> {res.reportingPeriod}
        </span>
        {res.isMockData && (
          <span className="px-2 py-0.5 rounded bg-amber-100 text-amber-800 dark:bg-amber-950 dark:text-amber-300">
            Mock Analytics
          </span>
        )}
        {res.limitations.map((lim, i) => (
          <span key={i} className="inline-flex items-center gap-1 text-slate-400">
            <AlertCircle className="h-3 w-3" /> {lim}
          </span>
        ))}
      </div>
    </div>
  );
}

export default function AIAssistantPage() {
  const [conversations, setConversations] = useState<AIConversationSummary[]>([]);
  const [activeConvId, setActiveConvId] = useState<string | null>(null);
  const [messages, setMessages] = useState<AIConversationMessage[]>([]);
  const [input, setInput] = useState("");
  const [preset, setPreset] = useState("last_30_days");
  const [sending, setSending] = useState(false);
  const bottomRef = useRef<HTMLDivElement | null>(null);

  const loadConversations = async () => {
    try {
      const list = await apiClient.getConversations();
      setConversations(list);
    } catch {
      // ignore initial load error
    }
  };

  useEffect(() => {
    loadConversations();
  }, []);

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: "smooth" });
  }, [messages, sending]);

  const selectConversation = async (id: string) => {
    setActiveConvId(id);
    const detail = await apiClient.getConversation(id);
    setMessages(detail.messages);
  };

  const startNewChat = () => {
    setActiveConvId(null);
    setMessages([]);
  };

  const handleDelete = async (e: React.MouseEvent, id: string) => {
    e.stopPropagation();
    await apiClient.deleteConversation(id);
    if (activeConvId === id) {
      startNewChat();
    }
    loadConversations();
  };

  const sendQuestion = async (questionText: string) => {
    const trimmed = questionText.trim();
    if (!trimmed || sending) return;

    const optimisticUserMsg: AIConversationMessage = {
      id: `temp-${Date.now()}`,
      role: "user",
      content: trimmed,
      createdAtUtc: new Date().toISOString(),
    };
    setMessages((prev) => [...prev, optimisticUserMsg]);
    setInput("");
    setSending(true);

    try {
      const res = await apiClient.askAssistant(trimmed, activeConvId ?? undefined, preset);
      setActiveConvId(res.conversationId);
      setMessages((prev) => [
        ...prev,
        {
          id: res.messageId,
          role: "assistant",
          content: res.response.answer,
          structuredResponse: res.response,
          createdAtUtc: new Date().toISOString(),
        },
      ]);
      loadConversations();
    } catch (err) {
      setMessages((prev) => [
        ...prev,
        {
          id: `err-${Date.now()}`,
          role: "assistant",
          content: err instanceof Error ? err.message : "Failed to analyze your question.",
          createdAtUtc: new Date().toISOString(),
        },
      ]);
    } finally {
      setSending(false);
    }
  };

  return (
    <div className="h-[calc(100vh-8rem)] flex gap-5">
      {/* Conversation History Sidebar */}
      <div className="hidden md:flex w-64 flex-col bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-3 shrink-0">
        <button
          onClick={startNewChat}
          className="w-full flex items-center justify-center gap-2 px-3 py-2 rounded-lg bg-indigo-600 hover:bg-indigo-700 text-white text-xs font-semibold transition-colors mb-3"
        >
          <Plus className="h-4 w-4" /> New Conversation
        </button>

        <div className="text-[11px] font-semibold uppercase tracking-wider text-slate-400 px-2 mb-2">
          Saved History
        </div>

        <div className="flex-1 overflow-y-auto space-y-1">
          {conversations.length === 0 && (
            <p className="text-xs text-slate-400 px-2 py-4 text-center">No saved conversations yet.</p>
          )}
          {conversations.map((c) => (
            <div
              key={c.id}
              onClick={() => selectConversation(c.id)}
              className={`group flex items-center justify-between gap-2 px-2.5 py-2 rounded-lg text-xs cursor-pointer transition-colors ${
                activeConvId === c.id
                  ? "bg-indigo-50 text-indigo-700 dark:bg-indigo-950/60 dark:text-indigo-300"
                  : "text-slate-600 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800"
              }`}
            >
              <div className="flex items-center gap-2 min-w-0">
                <MessageSquare className="h-3.5 w-3.5 shrink-0" />
                <span className="truncate">{c.title}</span>
              </div>
              <button
                onClick={(e) => handleDelete(e, c.id)}
                className="opacity-0 group-hover:opacity-100 p-1 rounded hover:text-rose-600"
                title="Delete conversation"
              >
                <Trash2 className="h-3.5 w-3.5" />
              </button>
            </div>
          ))}
        </div>
      </div>

      {/* Chat Area */}
      <div className="flex-1 flex flex-col bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 overflow-hidden">
        <div className="px-5 py-3.5 border-b border-slate-200 dark:border-slate-800 flex items-center justify-between">
          <div className="flex items-center gap-2.5">
            <div className="p-2 rounded-lg bg-indigo-50 dark:bg-indigo-950/60 text-indigo-600 dark:text-indigo-400">
              <Sparkles className="h-4 w-4" />
            </div>
            <div>
              <h1 className="text-sm font-semibold">AI Marketing Assistant</h1>
              <p className="text-[11px] text-slate-500 dark:text-slate-400">
                Powered by validated backend analytics tools (zero direct SQL)
              </p>
            </div>
          </div>

          <select
            value={preset}
            onChange={(e) => setPreset(e.target.value)}
            className="text-xs bg-slate-50 dark:bg-slate-800 border border-slate-200 dark:border-slate-700 rounded-lg px-2.5 py-1.5"
          >
            <option value="last_7_days">Last 7 days</option>
            <option value="last_30_days">Last 30 days</option>
            <option value="last_90_days">Last 90 days</option>
            <option value="last_12_months">Last 12 months</option>
          </select>
        </div>

        <div className="flex-1 overflow-y-auto p-5 space-y-5">
          {messages.length === 0 && (
            <div className="max-w-2xl mx-auto py-8 text-center space-y-6">
              <div>
                <h2 className="text-lg font-semibold">Ask anything about your Sitecore analytics</h2>
                <p className="text-xs text-slate-500 dark:text-slate-400 mt-1">
                  Select a suggested question below or type your own natural-language query.
                </p>
              </div>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5 text-left">
                {SUGGESTED_QUESTIONS.map((q) => (
                  <button
                    key={q}
                    onClick={() => sendQuestion(q)}
                    className="p-3 rounded-xl border border-slate-200 dark:border-slate-800 hover:border-indigo-400 hover:bg-indigo-50/40 dark:hover:bg-indigo-950/30 text-xs text-slate-700 dark:text-slate-300 transition-colors"
                  >
                    {q}
                  </button>
                ))}
              </div>
            </div>
          )}

          {messages.map((m) => (
            <div key={m.id} className={`flex ${m.role === "user" ? "justify-end" : "justify-start"}`}>
              <div
                className={`max-w-3xl rounded-2xl px-4 py-3 ${
                  m.role === "user"
                    ? "bg-indigo-600 text-white text-sm"
                    : "bg-slate-50 dark:bg-slate-950/70 border border-slate-200 dark:border-slate-800 w-full"
                }`}
              >
                {m.role === "user" ? (
                  m.content
                ) : m.structuredResponse ? (
                  <AssistantResultCard res={m.structuredResponse} />
                ) : (
                  <p className="text-sm">{m.content}</p>
                )}
              </div>
            </div>
          ))}

          {sending && (
            <div className="flex items-center gap-2 text-xs text-slate-500">
              <div className="h-4 w-4 animate-spin rounded-full border-2 border-indigo-600 border-t-transparent" />
              <span>Analyzing Sitecore metrics...</span>
            </div>
          )}
          <div ref={bottomRef} />
        </div>

        <form
          onSubmit={(e) => {
            e.preventDefault();
            sendQuestion(input);
          }}
          className="p-4 border-t border-slate-200 dark:border-slate-800 flex items-center gap-2"
        >
          <input
            type="text"
            value={input}
            onChange={(e) => setInput(e.target.value)}
            placeholder="Ask about traffic, underperforming pages, campaigns, or period comparisons..."
            className="flex-1 px-3.5 py-2.5 text-sm rounded-xl border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950 focus:outline-none focus:ring-2 focus:ring-indigo-500"
          />
          <button
            type="submit"
            disabled={sending || !input.trim()}
            className="inline-flex items-center gap-1.5 px-4 py-2.5 rounded-xl bg-indigo-600 hover:bg-indigo-700 disabled:opacity-50 text-white text-sm font-medium transition-colors"
          >
            <Send className="h-4 w-4" />
            <span className="hidden sm:inline">Ask</span>
          </button>
        </form>
      </div>
    </div>
  );
}
