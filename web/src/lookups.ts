import { useQuery } from '@tanstack/react-query'
import { fetchConditions, fetchMedications, fetchObservationCodes, type CodeSummary, fetchConditionsByCodes, fetchObservationCodesByCodes, fetchMedicationsByCodes } from './api'

/** 病名・処方薬・検査項目の一覧（条件ビルダーと集計グラフのプルダウンで使う） */
export type Lookup = 'conditions' | 'medications' | 'observationCodes'

const fetchers: Record<Lookup, () => Promise<CodeSummary[]>> = {
  conditions: fetchConditions,
  medications: fetchMedications,
  observationCodes: fetchObservationCodes,
}

export const lookupPlaceholders: Record<Lookup, string> = {
  conditions: '病名を選ぶ',
  medications: '処方薬を選ぶ',
  observationCodes: '検査項目を選ぶ',
}

/** 一覧の取得は React Query がまとめてくれる（同じ一覧を何度も取りに行かない） */
export function useLookup(lookup: Lookup) {
  return useQuery({ queryKey: ['lookup', lookup], queryFn: fetchers[lookup], staleTime: 5 * 60_000 })
}

const codeFetchers: Record<Lookup, (codes: string[]) => Promise<CodeSummary[]>> = {
  conditions: fetchConditionsByCodes,
  medications: fetchMedicationsByCodes,
  observationCodes: fetchObservationCodesByCodes,
}

// 今のデータになければ data は null
export function useLookupCode(lookup: Lookup, code: string, enabled: boolean) {
  return useQuery({
    queryKey: ['lookup', lookup, 'code', code],
    queryFn: async () => (await codeFetchers[lookup]([code])).find((item) => item.code === code) ?? null,
    enabled,
    staleTime: 5 * 60_000,
  })
}