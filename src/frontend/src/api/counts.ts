import { ref } from 'vue'
import type { PartPhoto } from './parts'

export interface CountError {
  code: string
  message: string
  current?: number
}

/** The answer to a successful add: the new count of the part in the place. */
export interface Added {
  partId: number
  articleNumber: string
  placeId: number
  placeName: string
  count: number
}

export interface PartPlace {
  placeId: number
  name: string
  count: number
}

/** One part with its total and the places holding it, in place order. */
export interface PartDetail {
  id: number
  articleNumber: string
  name: string
  photo: PartPhoto | null
  total: number
  places: PartPlace[]
}

export type AddToCountResult =
  | { kind: 'saved'; added: Added }
  | { kind: 'refused'; errors: CountError[] }
  | { kind: 'gone'; errors: CountError[] }
  | { kind: 'failed' }

export type SetCountResult =
  | { kind: 'saved'; part: PartDetail }
  | { kind: 'refused'; errors: CountError[] }
  | { kind: 'gone'; errors: CountError[] }
  | { kind: 'failed' }

export type GetPartResult =
  { kind: 'found'; part: PartDetail } | { kind: 'gone' } | { kind: 'failed' }

/**
 * The place picked for sorting. It lives only in this page's memory: kept while moving between pages in the app,
 * gone after a reload; nothing is stored in the browser.
 */
export const sortPlaceId = ref<number | null>(null)

async function readErrors(response: Response): Promise<CountError[] | null> {
  try {
    const data = (await response.json()) as { errors?: CountError[] }
    return Array.isArray(data.errors) && data.errors.length > 0 ? data.errors : null
  } catch {
    return null
  }
}

/** Adds to the count of a part in a place; the count is sent as typed and the server checks it. */
export async function addToCount(
  placeId: number | null,
  partId: number | null,
  countText: string,
): Promise<AddToCountResult> {
  try {
    const response = await fetch('/api/counts', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ placeId, partId, count: countText }),
    })
    if (response.status === 200) return { kind: 'saved', added: (await response.json()) as Added }
    if (response.status === 400 || response.status === 404 || response.status === 409) {
      const errors = await readErrors(response)
      if (errors) return { kind: response.status === 404 ? 'gone' : 'refused', errors }
    }
    return { kind: 'failed' }
  } catch {
    return { kind: 'failed' }
  }
}

/** Sets the count of a part in a place exactly; 0 removes the part from the place. */
export async function setCount(
  partId: number,
  placeId: number,
  countText: string,
): Promise<SetCountResult> {
  try {
    const response = await fetch(`/api/counts/${partId}/${placeId}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ count: countText }),
    })
    if (response.status === 200)
      return { kind: 'saved', part: (await response.json()) as PartDetail }
    if (response.status === 400 || response.status === 404) {
      const errors = await readErrors(response)
      if (errors) return { kind: response.status === 404 ? 'gone' : 'refused', errors }
    }
    return { kind: 'failed' }
  } catch {
    return { kind: 'failed' }
  }
}

/** One part with its places; gone when there is no such part. */
export async function getPart(id: number): Promise<GetPartResult> {
  try {
    const response = await fetch(`/api/parts/${id}`)
    if (response.status === 200)
      return { kind: 'found', part: (await response.json()) as PartDetail }
    if (response.status === 404) return { kind: 'gone' }
    return { kind: 'failed' }
  } catch {
    return { kind: 'failed' }
  }
}
