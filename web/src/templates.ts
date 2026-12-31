import { postJson, request } from "./api";
import type { Criterion } from "./criteria";

export type SaveTemplateRequest = {
    name: string
    description: string
    isShared: boolean
    criteria: Criterion
}

export type UpdateTemplateRequest = {
    name: string
    description: string
    isShared: boolean
    criteria: Criterion
    version: number
}

export type CriteriaTemplate = {
    id: number
    name: string
    description: string
    isShared: boolean
    isMine: boolean
    canEdit: boolean
    canDelete: boolean
    ownerUserName: string
    ownerDisplayName: string
    criteria: Criterion
    codeLabels: Record<string, string>
    version: number
    updatedAt: string
}

export const createTemplate = (body: SaveTemplateRequest) =>
    postJson<CriteriaTemplate>('/api/criteria-templates', body)

export const updateTemplate = (id: number, body: UpdateTemplateRequest) =>
    request<CriteriaTemplate>(`/api/criteria-templates/${id}`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body),
    })
