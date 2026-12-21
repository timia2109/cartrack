import { useState, type ReactNode } from "react";
import { useMutation } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { useApi, useSession } from "../api";
import { CatalogTypePreferencesPanel } from "../CatalogTypePreferencesPanel";
import { CatalogSearchPanel } from "../CatalogSearchPanel";
import { ApiKeysPanel } from "./ApiKeysPanel";
import { CountrySelect } from "../components/CountrySelect";
import { ErrorNotice, PageTitle } from "../components/Shared";

export function SettingsPage({ theme, catalogRefresh, typeRefresh, onTypesChanged }: { theme: ReactNode; catalogRefresh: number; typeRefresh: number; onTypesChanged: () => void }) {
  const { t } = useTranslation("app");
  const { user, csrfToken, onCountryChanged } = useSession();
  const api = useApi();
  const [country, setCountry] = useState(user.defaultPlateCountryCode ?? "");
  const save = useMutation({ mutationFn: async (countryCode: string) => {
    await api.request("/api/v1/me/preferences/plate-country", { method: "PUT", body: { countryCode: countryCode || null } });
    return countryCode;
  }, onSuccess: countryCode => onCountryChanged(countryCode || null) });
  return <>
    <PageTitle title={t("nav.settings")}/>
    <section className="rounded-box border border-base-300 bg-base-100 p-4 sm:p-5 space-y-4">
      <h2 className="font-semibold text-lg">{t("personalPreferences")}</h2>{theme}
      <div className="flex gap-3 flex-wrap items-end"><div className="w-full sm:w-80"><CountrySelect value={country} onChange={setCountry} allowDefault/></div><button type="button" className="btn btn-primary" disabled={!csrfToken || save.isPending || country === (user.defaultPlateCountryCode ?? "")} onClick={() => save.mutate(country)}>{t("save")}</button></div>
      {save.isError && <ErrorNotice error={save.error}/>}
    </section>
    <ApiKeysPanel/>
    <CatalogTypePreferencesPanel csrfToken={csrfToken} refreshKey={catalogRefresh} onChanged={onTypesChanged}/>
    <CatalogSearchPanel refreshKey={catalogRefresh + typeRefresh}/>
  </>;
}
