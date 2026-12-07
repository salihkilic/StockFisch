export interface Place {
  id: number
  name: string
  /** The sum of the place's counts over all parts. */
  pieces: number
}

export interface PlaceError {
  code: string
  message: string
  existingPlace?: { id: number; name: string }
  pieces?: number
}

export type SavePlaceResult =
  | { kind: 'saved'; place: Place }
  | { kind: 'refused'; errors: PlaceError[] }
  | { kind: 'gone' }
  | { kind: 'failed' }

export type RemovePlaceResult =
  | { kind: 'removed' }
  | { kind: 'refused'; errors: PlaceError[] }
  | { kind: 'gone' }
  | { kind: 'failed' }

/** A whole number with a comma between thousands, such as 1,230. */
export function formatNumber(n: number): string {
  return n.toLocaleString('en-US')
}

/** All places, in the order the server gives (place order). */
export async function listPlaces(): Promise<Place[]> {
  const response = await fetch('/api/places')
  if (!response.ok) throw new Error(`Listing places failed with ${response.status}.`)
  return (await response.json()) as Place[]
}

async function readErrors(response: Response): Promise<PlaceError[] | null> {
  try {
    const data = (await response.json()) as { errors?: PlaceError[] }
    return Array.isArray(data.errors) && data.errors.length > 0 ? data.errors : null
  } catch {
    return null
  }
}

async function sendName(url: string, method: 'POST' | 'PUT', name: string, ok: number) {
  try {
    const response = await fetch(url, {
      method,
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ name }),
    })
    if (response.status === ok) {
      return { kind: 'saved', place: (await response.json()) as Place } as SavePlaceResult
    }
    if (response.status === 404) return { kind: 'gone' } as SavePlaceResult
    if (response.status === 400 || response.status === 409) {
      const errors = await readErrors(response)
      if (errors) return { kind: 'refused', errors } as SavePlaceResult
    }
    return { kind: 'failed' } as SavePlaceResult
  } catch {
    return { kind: 'failed' } as SavePlaceResult
  }
}

/** Adds a place; the name is sent as typed and the server tidies and checks it. */
export function addPlace(name: string): Promise<SavePlaceResult> {
  return sendName('/api/places', 'POST', name, 201)
}

/** Renames a place; a 404 means it no longer exists. */
export function renamePlace(id: number, name: string): Promise<SavePlaceResult> {
  return sendName(`/api/places/${id}`, 'PUT', name, 200)
}

/** Removes a place that holds nothing; a 409 means it still holds parts. */
export async function removePlace(id: number): Promise<RemovePlaceResult> {
  try {
    const response = await fetch(`/api/places/${id}`, { method: 'DELETE' })
    if (response.status === 204) return { kind: 'removed' }
    if (response.status === 404) return { kind: 'gone' }
    if (response.status === 409) {
      const errors = await readErrors(response)
      if (errors) return { kind: 'refused', errors }
    }
    return { kind: 'failed' }
  } catch {
    return { kind: 'failed' }
  }
}

/** The message for a place that still holds parts, the same as the server's. */
export function notEmptyMessage(name: string, pieces: number): string {
  return `"${name}" still holds ${formatNumber(pieces)} pieces, so it can't be removed.`
}
