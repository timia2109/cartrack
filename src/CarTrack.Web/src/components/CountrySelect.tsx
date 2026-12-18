import { useMemo } from "react";
import { useQuery } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { useApi } from "../api";

export function CountrySelect({ value, onChange, disabled = false, allowDefault = false }: { value: string; onChange: (value: string) => void; disabled?: boolean; allowDefault?: boolean }) {
  const { t, i18n } = useTranslation("app");
  const api = useApi();
  const query = useQuery({ queryKey: ["countries"], queryFn: ({ signal }) => api.get<string[]>("/api/v1/reference/countries", signal), staleTime: Infinity });
  const language = i18n.resolvedLanguage ?? "en";
  const options = useMemo(() => {
    const names = new Intl.DisplayNames([language], { type: "region" });
    const codes = query.data ?? ["DE", ...(value && value !== "DE" ? [value] : [])];
    return codes.map(code => ({ code, name: names.of(code) ?? code })).sort((a, b) => a.name.localeCompare(b.name, language));
  }, [query.data, language, value]);
  return <label className="flex flex-col gap-1 text-sm font-medium">{t("country")}<select className="select select-bordered w-full" value={value} onChange={event => onChange(event.target.value)} disabled={disabled}>
    {allowDefault && <option value="">{t("defaultGermany")}</option>}{options.map(option => <option value={option.code} key={option.code}>{option.name} ({option.code})</option>)}
  </select></label>;
}
