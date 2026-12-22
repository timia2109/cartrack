import { expect, spyOn, test } from "bun:test";
import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { I18nextProvider } from "react-i18next";
import { SessionProvider } from "../src/api";
import { VehicleOdometerSection } from "../src/features/VehicleOdometerSection";
import { initializeI18n } from "../src/i18n";

test("retries a failed odometer write using the same measurement ID and updates the vehicle history", async () => {
  const initial = { kilometers: 800, ambiguous: false, readings: [] };
  const saved = { kilometers: 900, ambiguous: false, readings: [{ id: "fixture-reading", kilometers: 900, measuredAt: "2025-01-01T10:00:00Z", date: null, kind: "Measurement" }] };
  let posts = 0;
  const fetchMock = spyOn(globalThis, "fetch").mockImplementation(Object.assign(async (_url: RequestInfo | URL, options?: RequestInit) => {
    if (options?.method === "POST") return ++posts === 1 ? Response.json({}, { status: 503 }) : Response.json(saved);
    return Response.json(posts > 1 ? saved : initial);
  }, { preconnect: globalThis.fetch.preconnect }));
  try {
    const i18n = await initializeI18n("en");
    await act(async () => render(<I18nextProvider i18n={i18n}>
      <SessionProvider value={{ user: { id: "fixture-user", displayName: "Example", language: "en", theme: "System", isAdmin: false },
        csrfToken: "fixture-token", onExpired() {}, onCountryChanged() {} }}>
        <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
          <VehicleOdometerSection vehicleId="fixture-vehicle"/>
        </QueryClientProvider>
      </SessionProvider>
    </I18nextProvider>));
    expect(await screen.findByText("800 km")).toBeDefined();
    fireEvent.click(screen.getByRole("button", { name: "Record vehicle reading" }));
    const dialog = screen.getByRole("dialog");
    fireEvent.change(within(dialog).getByRole("spinbutton"), { target: { value: "900" } });
    const save = within(dialog).getByRole("button", { name: "Save" });
    fireEvent.click(save);
    expect(await within(dialog).findByRole("alert")).toBeDefined();
    fireEvent.click(save);
    expect(await screen.findByText(/ · Vehicle reading$/)).toBeDefined();
    const requests = fetchMock.mock.calls.filter(([, options]) => options?.method === "POST");
    expect(requests.length).toBe(2);
    const first = JSON.parse(String(requests[0]![1]?.body)), second = JSON.parse(String(requests[1]![1]?.body));
    expect(first.kilometers).toBe(900);
    expect(first.requestId).toBeString();
    expect(second).toEqual(first);
  } finally { fetchMock.mockRestore(); }
});
