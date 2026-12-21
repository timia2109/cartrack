import { expect, spyOn, test } from "bun:test";
import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { I18nextProvider } from "react-i18next";
import { SessionProvider } from "../src/api";
import { ApiKeysPanel } from "../src/features/ApiKeysPanel";
import { initializeI18n } from "../src/i18n";

test("lists personal keys, reveals a newly issued secret once, and individually revokes it", async () => {
  const key = { id: "fixture-key", name: "Fixture integration", createdAt: "2026-01-01T10:00:00Z", expiresAt: null, revokedAt: null as string | null };
  let created = false;
  const fetchMock = spyOn(globalThis, "fetch").mockImplementation(Object.assign(async (_url: Parameters<typeof fetch>[0], options?: Parameters<typeof fetch>[1]) => {
    if (options?.method === "POST") {
      created = true;
      expect(new Headers(options.headers).get("X-CSRF-TOKEN")).toBe("fixture-token");
      expect(JSON.parse(String(options.body))).toEqual({ name: key.name, expiresAt: null });
      return Response.json({ key, secret: "fixture-secret" }, { status: 201 });
    }
    if (options?.method === "DELETE") {
      key.revokedAt = "2026-01-02T10:00:00Z";
      return new Response(null, { status: 204 });
    }
    return Response.json(created ? [key] : []);
  }, { preconnect: globalThis.fetch.preconnect }));
  try {
    const i18n = await initializeI18n("en");
    await act(async () => render(<I18nextProvider i18n={i18n}>
      <SessionProvider value={{ user: { id: "fixture-user", displayName: "Example", language: "en", theme: "System", isAdmin: false }, csrfToken: "fixture-token", onExpired() {}, onCountryChanged() {} }}>
        <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
          <ApiKeysPanel/>
        </QueryClientProvider>
      </SessionProvider>
    </I18nextProvider>));
    expect(await screen.findByText("No API keys yet.")).toBeDefined();
    fireEvent.change(screen.getByLabelText("Key name"), { target: { value: key.name } });
    fireEvent.submit(screen.getByRole("button", { name: "Create key" }).closest("form")!);
    expect((await screen.findByLabelText("Secret API key") as HTMLTextAreaElement).value).toBe("fixture-secret");
    fireEvent.click(screen.getByRole("button", { name: "I have saved the key" }));
    expect(screen.queryByLabelText("Secret API key")).toBeNull();
    fireEvent.click(await screen.findByRole("button", { name: "Revoke" }));
    expect(await screen.findByText("Revoked")).toBeDefined();
    await waitFor(() => expect(fetchMock.mock.calls.some(([url, options]) => url === "/api/v1/me/api-keys/fixture-key" && options?.method === "DELETE")).toBe(true));
  } finally { fetchMock.mockRestore(); }
});
