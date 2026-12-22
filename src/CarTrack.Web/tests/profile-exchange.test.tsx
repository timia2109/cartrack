import { expect, spyOn, test } from "bun:test";
import { act, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { I18nextProvider } from "react-i18next";
import { MemoryRouter } from "react-router";
import type { ReactNode } from "react";
import { SessionProvider } from "../src/api";
import { VehicleExportButton, VehicleImportButton } from "../src/features/VehicleProfileExchange";
import { initializeI18n } from "../src/i18n";

async function renderExchange(children: ReactNode) {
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

test("exports an archive with explicitly selected VIN and plates omitted by default", async () => {
  const click = spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(() => {});
  const fetchMock = spyOn(globalThis, "fetch").mockResolvedValue(new Response("fixture ZIP", { headers: { "Content-Type": "application/zip" } }));
  try {
    await renderExchange(<VehicleExportButton vehicleId="fixture-vehicle"/>);
    fireEvent.click(screen.getByRole("button", { name: "Export vehicle profile" }));
    const vin = screen.getByRole("checkbox", { name: "Include VIN" }) as HTMLInputElement;
    const plates = screen.getByRole("checkbox", { name: "Include license plates" }) as HTMLInputElement;
    expect(vin.checked).toBe(false);
    expect(plates.checked).toBe(false);
    fireEvent.click(vin);
    fireEvent.click(screen.getByRole("button", { name: "Download ZIP" }));
    await waitFor(() => expect(click).toHaveBeenCalledTimes(1));
    const [url, options] = fetchMock.mock.calls[0]!;
    expect(url).toBe("/api/v1/vehicles/fixture-vehicle/profile-export?includeVin=true&includePlates=false");
    expect(new Headers(options?.headers).get("X-CarTrack-User")).toBe("fixture-user");
    expect(options?.cache).toBe("no-store");
  } finally { fetchMock.mockRestore(); click.mockRestore(); }
});

test("uploads the selected ZIP as raw bytes with CSRF and shows an import conflict", async () => {
  const fetchMock = spyOn(globalThis, "fetch").mockResolvedValue(Response.json({ code: "duplicate_vin" }, { status: 409 }));
  try {
    await renderExchange(<VehicleImportButton/>);
    fireEvent.click(screen.getByRole("button", { name: "Import vehicle profile" }));
    const dialog = screen.getByRole("dialog");
    const file = new File(["fictional ZIP"], "example.zip", { type: "application/zip" });
    fireEvent.change(within(dialog).getByLabelText("ZIP archive"), { target: { files: [file] } });
    fireEvent.submit(within(dialog).getByRole("button", { name: "Import vehicle profile" }).closest("form")!);
    expect(await within(dialog).findByRole("alert")).toBeDefined();
    const [url, options] = fetchMock.mock.calls[0]!;
    expect(url).toBe("/api/v1/vehicles/profile-import");
    expect(options?.method).toBe("POST");
    expect(options?.body).toBe(file);
    const headers = new Headers(options?.headers);
    expect(headers.get("Content-Type")).toBe("application/zip");
    expect(headers.get("X-CSRF-TOKEN")).toBe("fixture-token");
    expect(headers.get("X-CarTrack-User")).toBe("fixture-user");
  } finally { fetchMock.mockRestore(); }
});
