import { expect, spyOn, test } from "bun:test";
import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { I18nextProvider } from "react-i18next";
import { MemoryRouter } from "react-router";
import type { ReactNode } from "react";
import { SessionProvider } from "../src/api";
import { InviteButton, SharingPage } from "../src/features/SharingPage";
import { initializeI18n } from "../src/i18n";

async function renderSharing(children: ReactNode) {
  const i18n = await initializeI18n("en");
  await act(async () => render(<I18nextProvider i18n={i18n}>
    <SessionProvider value={{ user: { id: "fixture-user", displayName: "Example", language: "en", theme: "System", isAdmin: false },
      csrfToken: "fixture-token", onExpired() {}, onCountryChanged() {} }}>
      <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
        <MemoryRouter>{children}</MemoryRouter>
      </QueryClientProvider>
    </SessionProvider>
  </I18nextProvider>));
}

test("selects a known user by immutable ID and sends a single drive proposal", async () => {
  const fetchMock = spyOn(globalThis, "fetch").mockImplementation(Object.assign(async (path: RequestInfo | URL, options?: RequestInit) => {
    if (options?.method === "POST") return Response.json({ id: "fixture-invitation" }, { status: 201 });
    expect(path).toBe("/api/v1/sharing/users?q=Driver");
    return Response.json({ users: [{ id: "fixture-recipient", displayName: "Example Driver", userName: "example-driver" }] });
  }, { preconnect: globalThis.fetch.preconnect }));
  try {
    await renderSharing(<InviteButton vehicleId="fixture-vehicle" drivingEventId="fixture-drive"/>);
    fireEvent.click(screen.getByRole("button", { name: "Propose another driver" }));
    const dialog = screen.getByRole("dialog");
    const send = within(dialog).getByRole("button", { name: "Send invitation" }) as HTMLButtonElement;
    expect(send.disabled).toBe(true);
    fireEvent.change(within(dialog).getByRole("searchbox"), { target: { value: "Driver" } });
    fireEvent.click(await within(dialog).findByRole("radio", { name: "Example Driver · @example-driver" }));
    fireEvent.click(send);
    expect(await within(dialog).findByText("Invitation sent.")).toBeDefined();
    const post = fetchMock.mock.calls.find(([, options]) => options?.method === "POST")!;
    expect(post[0]).toBe("/api/v1/sharing/invitations");
    expect(JSON.parse(String(post[1]?.body))).toEqual({ vehicleId: "fixture-vehicle", drivingEventId: "fixture-drive", recipientId: "fixture-recipient", confirmHistoricalProfile: false });
    expect(new Headers(post[1]?.headers).get("X-CSRF-TOKEN")).toBe("fixture-token");
  } finally { fetchMock.mockRestore(); }
});

test("shows an incoming invitation preview and declines it without accessing the original vehicle", async () => {
  let declined = false;
  const fetchMock = spyOn(globalThis, "fetch").mockImplementation(Object.assign(async (path: RequestInfo | URL, options?: RequestInit) => {
    if (options?.method === "POST") {
      expect(path).toBe("/api/v1/sharing/invitations/fixture-invitation/decline");
      declined = true;
      return new Response(null, { status: 204 });
    }
    return Response.json({ page: 1, limit: 25, total: 1, invitations: [{ id: "fixture-invitation", kind: "Drive", status: declined ? "Declined" : "Pending",
      direction: "Incoming", otherUser: { id: "fixture-sender", displayName: "Example Owner", userName: null },
      manufacturerName: "Fictional", modelName: "Coupe", date: { year: 2025 }, distanceKm: 42, vehicleId: null,
      driveSnapshot: { modelYear: 2020, buildYear: null, color: null, trim: null, powerKw: 70, displacementCc: null,
        plates: [{ countryCode: "DE", displayValue: "XX CT 500" }], imageCount: 1 } }] });
  }, { preconnect: globalThis.fetch.preconnect }));
  try {
    await renderSharing(<SharingPage/>);
    expect(await screen.findByRole("heading", { name: "Fictional Coupe" })).toBeDefined();
    expect(screen.getByText("70 kW")).toBeDefined();
    expect(screen.getByText("DE · XX CT 500")).toBeDefined();
    expect(screen.getByText("1 selected photo")).toBeDefined();
    expect(screen.queryByRole("link", { name: "Open vehicle" })).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Decline" }));
    expect(await screen.findByText("Declined")).toBeDefined();
    expect(fetchMock.mock.calls.every(([path]) => String(path).startsWith("/api/v1/sharing/"))).toBe(true);
  } finally { fetchMock.mockRestore(); }
});

test("includes confirmed historical profile and only explicitly selected photos in a driver proposal", async () => {
  const fetchMock = spyOn(globalThis, "fetch").mockImplementation(Object.assign(async (path: RequestInfo | URL, options?: RequestInit) => {
    if (options?.method === "POST") return Response.json({ id: "fixture-invitation" }, { status: 201 });
    if (String(path).endsWith("/images")) return Response.json({ images: [
      { id: "fixture-image-a", sourceTitle: "First photo" }, { id: "fixture-image-b", sourceTitle: "Second photo" },
    ] });
    if (String(path).includes("/content")) return new Response(null, { status: 404 });
    return Response.json({ users: [{ id: "fixture-recipient", displayName: "Example Driver", userName: "example-driver" }] });
  }, { preconnect: globalThis.fetch.preconnect }));
  try {
    await renderSharing(<InviteButton vehicleId="fixture-vehicle" drivingEventId="fixture-drive"/>);
    fireEvent.click(screen.getByRole("button", { name: "Propose another driver" }));
    const dialog = screen.getByRole("dialog");
    fireEvent.change(within(dialog).getByRole("searchbox"), { target: { value: "Driver" } });
    fireEvent.click(await within(dialog).findByRole("radio", { name: "Example Driver · @example-driver" }));
    const confirmation = within(dialog).getByRole("checkbox", { name: /I confirm/ });
    expect((confirmation as HTMLInputElement).checked).toBe(false);
    expect(fetchMock.mock.calls.some(([path]) => String(path).endsWith("/images"))).toBe(false);
    fireEvent.click(confirmation);
    const first = await within(dialog).findByRole("checkbox", { name: "First photo" }) as HTMLInputElement;
    const second = within(dialog).getByRole("checkbox", { name: "Second photo" }) as HTMLInputElement;
    expect(first.checked).toBe(false);
    expect(second.checked).toBe(false);
    fireEvent.click(second);
    fireEvent.click(within(dialog).getByRole("button", { name: "Send invitation" }));
    expect(await within(dialog).findByText("Invitation sent.")).toBeDefined();
    const post = fetchMock.mock.calls.find(([, options]) => options?.method === "POST")!;
    expect(JSON.parse(String(post[1]?.body))).toMatchObject({ confirmHistoricalProfile: true, imageIds: ["fixture-image-b"] });
  } finally { fetchMock.mockRestore(); }
});
