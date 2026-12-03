export type Category = { id: number; name: string }
export type TagGroup = { id: number; name: string }
export type Tag = { id: number; name: string; tagGroupId: number; tagGroupName: string; color: string }
export type ContentParameter = { id: number; name: string; kind: 'string' | 'number' | 'link'; value: string; help: string | null }
export type ContentParameterInput = Omit<ContentParameter, 'id'>
export const ContentStatus = { Draft: 0, InReview: 1, Active: 2, Archived: 3 } as const
export type ContentStatus = typeof ContentStatus[keyof typeof ContentStatus]
export type Content = { id: number; isFrozen: boolean; cid: string; name: string; description: string; categoryId: number; contentStatus: ContentStatus; previewFileId: number | null; tagIds: number[] }
export type ContentInput = Pick<Content, 'name' | 'description' | 'categoryId'> & { tagIds?: number[]; contentStatus?: ContentStatus }
export type VersionStatus = 'draft' | 'published' | 'archived'
export const Platform = { Other: 0, Revit: 1, AutoCad: 2 } as const
export type Platform = typeof Platform[keyof typeof Platform]
export const PublishStatus = { Draft: 0, Ready: 1, Withdrawn: 2 } as const
export type PublishStatus = typeof PublishStatus[keyof typeof PublishStatus]
export type ContentVersion = { id: number; vid: string | null; contentId: number; fileIds: number[]; name: string; date: string; status: VersionStatus; platform: Platform; publishStatus: PublishStatus; application: string; applicationVersion: string }
export type ContentVersionInput = Pick<ContentVersion, 'name' | 'date' | 'platform' | 'publishStatus' | 'application' | 'applicationVersion'> & { status?: VersionStatus }
export type ContentHistoryEvent = { id: number; contentId: number; occurredAt: string; description: string; author: string }

const baseUrl = (import.meta.env.VITE_API_URL as string | undefined)?.replace(/\/$/, '') ?? ''

async function request<T>(path: string, options?: RequestInit): Promise<T> {
  const response = await fetch(`${baseUrl}${path}`, options)
  if (!response.ok) {
    const body = await response.json().catch(() => null)
    throw new Error(body?.message ?? body?.title ?? `Ошибка API: ${response.status}`)
  }
  if (response.status === 204) return undefined as T
  return response.json() as Promise<T>
}

const json = (method: string, body: unknown): RequestInit => ({
  method,
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify(body),
})

export const api = {
  categories: () => request<Category[]>('/api/categories'),
  createCategory: (name: string) => request<Category>('/api/categories', json('POST', { name })),
  updateCategory: (id: number, name: string) => request<void>(`/api/categories/${id}`, json('PUT', { name })),
  deleteCategory: (id: number) => request<void>(`/api/categories/${id}`, { method: 'DELETE' }),
  tagGroups: () => request<TagGroup[]>('/api/tag-groups'),
  tags: () => request<Tag[]>('/api/tags'),
  createTag: (name: string, tagGroupId: number, color?: string) => request<Tag>('/api/tags', json('POST', { name, tagGroupId, color })),
  updateTag: (id: number, name: string, tagGroupId: number, color?: string) => request<void>(`/api/tags/${id}`, json('PUT', { name, tagGroupId, color })),
  deleteTag: (id: number) => request<void>(`/api/tags/${id}`, { method: 'DELETE' }),
  content: () => request<Content[]>('/api/content'),
  createContent: (data: ContentInput) => request<Content>('/api/content', json('POST', data)),
  contentParameters: (id: number) => request<ContentParameter[]>(`/api/content/${id}/parameters`),
  contentParameter: (id: number, parameterId: number) => request<ContentParameter>(`/api/content/${id}/parameters/${parameterId}`),
  createContentParameter: (id: number, data: ContentParameterInput) => request<ContentParameter>(`/api/content/${id}/parameters`, json('POST', data)),
  updateContentParameter: (id: number, parameterId: number, data: ContentParameterInput) => request<void>(`/api/content/${id}/parameters/${parameterId}`, json('PUT', data)),
  deleteContentParameter: (id: number, parameterId: number) => request<void>(`/api/content/${id}/parameters/${parameterId}`, { method: 'DELETE' }),
  updateContent: (id: number, data: ContentInput) => request<void>(`/api/content/${id}`, json('PUT', data)),
  deleteContent: (id: number) => request<void>(`/api/content/${id}`, { method: 'DELETE' }),
  uploadPreview: (contentId: number, file: File) => {
    const data = new FormData(); data.append('file', file)
    return request<Content>(`/api/content/${contentId}/preview`, { method: 'POST', body: data })
  },
  deletePreview: (contentId: number) => request<void>(`/api/content/${contentId}/preview`, { method: 'DELETE' }),
  contentHistory: (contentId: number) => request<ContentHistoryEvent[]>(`/api/content/${contentId}/history`),
  addContentHistoryEvent: (contentId: number, description: string) => request<ContentHistoryEvent>(`/api/content/${contentId}/history`, json('POST', { description })),
  versions: () => request<ContentVersion[]>('/api/content-versions'),
  createVersion: (contentId: number, data: ContentVersionInput) => request<ContentVersion>('/api/content-versions', json('POST', { contentId, ...data })),
  updateVersion: (id: number, data: ContentVersionInput) => request<void>(`/api/content-versions/${id}`, json('PUT', data)),
  updatePublishStatus: (id: number, publishStatus: PublishStatus) => request<void>(`/api/content-versions/${id}/publish-status`, json('PUT', { publishStatus })),
  deleteVersion: (id: number) => request<void>(`/api/content-versions/${id}`, { method: 'DELETE' }),
  uploadFile: (versionId: number, file: File) => {
    const data = new FormData(); data.append('file', file)
    return request<ContentVersion>(`/api/content-versions/${versionId}/file`, { method: 'POST', body: data })
  },
  fileUrl: (fileId: number) => `${baseUrl}/api/content-files/${fileId}/content`,
}
