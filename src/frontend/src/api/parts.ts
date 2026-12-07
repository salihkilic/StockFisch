export interface PhotoSize {
  width: number
  height: number
}

/** A saved photo: its displayed size and its version, which changes whenever it is replaced or removed. */
export interface PartPhoto extends PhotoSize {
  version: number
}

export interface Part {
  id: number
  articleNumber: string
  name: string
  photo: PartPhoto | null
  /** The sum of the part's counts over all places. */
  total: number
}

export interface PartError {
  code: string
  message: string
  existingPart?: { articleNumber: string; name: string }
}

export type AddPartResult =
  { kind: 'saved'; part: Part } | { kind: 'refused'; errors: PartError[] } | { kind: 'failed' }

/** What an edit does with the photo: keep it, remove it, or replace it with a newly chosen file. */
export type PhotoChoice = { kind: 'keep' } | { kind: 'remove' } | { kind: 'replace'; file: File }

export type UpdatePartResult =
  | { kind: 'saved'; part: Part }
  | { kind: 'refused'; errors: PartError[] }
  | { kind: 'gone' }
  | { kind: 'failed' }

/** All parts, in the order the server gives (natural order of article number). */
export async function listParts(): Promise<Part[]> {
  const response = await fetch('/api/parts')
  if (!response.ok) throw new Error(`Listing parts failed with ${response.status}.`)
  return (await response.json()) as Part[]
}

/** Sends the fields as typed and the chosen file whatever its size; the server tidies and checks them. */
export async function addPart(
  articleNumber: string,
  name: string,
  photo?: File | null,
): Promise<AddPartResult> {
  const body = new FormData()
  body.append('articleNumber', articleNumber)
  body.append('name', name)
  if (photo) body.append('photo', photo)

  try {
    const response = await fetch('/api/parts', { method: 'POST', body })
    if (response.status === 201) {
      return { kind: 'saved', part: (await response.json()) as Part }
    }
    if (response.status === 400 || response.status === 409) {
      const data = (await response.json()) as { errors?: PartError[] }
      if (Array.isArray(data.errors) && data.errors.length > 0) {
        return { kind: 'refused', errors: data.errors }
      }
    }
    return { kind: 'failed' }
  } catch {
    return { kind: 'failed' }
  }
}

/**
 * Edits a part. Sends the fields as typed and a new file whatever its size; the server tidies and checks them.
 * A 404 means the part no longer exists.
 */
export async function updatePart(
  id: number,
  articleNumber: string,
  name: string,
  photo: PhotoChoice,
): Promise<UpdatePartResult> {
  const body = new FormData()
  body.append('articleNumber', articleNumber)
  body.append('name', name)
  if (photo.kind === 'replace') body.append('photo', photo.file)
  else if (photo.kind === 'remove') body.append('removePhoto', 'true')

  try {
    const response = await fetch(`/api/parts/${id}`, { method: 'PUT', body })
    if (response.status === 200) {
      return { kind: 'saved', part: (await response.json()) as Part }
    }
    if (response.status === 404) return { kind: 'gone' }
    if (response.status === 400 || response.status === 409) {
      const data = (await response.json()) as { errors?: PartError[] }
      if (Array.isArray(data.errors) && data.errors.length > 0) {
        return { kind: 'refused', errors: data.errors }
      }
    }
    return { kind: 'failed' }
  } catch {
    return { kind: 'failed' }
  }
}

export type DeletePartResult = { kind: 'deleted' } | { kind: 'gone' } | { kind: 'failed' }

/** Deletes a part with its photo for good. A 404 means the part no longer exists. */
export async function deletePart(id: number): Promise<DeletePartResult> {
  try {
    const response = await fetch(`/api/parts/${id}`, { method: 'DELETE' })
    if (response.status === 204) return { kind: 'deleted' }
    if (response.status === 404) return { kind: 'gone' }
    return { kind: 'failed' }
  } catch {
    return { kind: 'failed' }
  }
}

/** The address of a part's list preview; the version makes the browser fetch a replaced photo anew. */
export function thumbnailUrl(part: Part): string {
  return `/api/parts/${part.id}/thumbnail?v=${part.photo?.version ?? 0}`
}

/** The size to show a photo at: scaled down to fit within 64 x 64, keeping its proportions, never enlarged. */
export function photoDisplaySize(photo: PhotoSize, box = 64): PhotoSize {
  const scale = Math.min(1, box / Math.max(photo.width, photo.height))
  return {
    width: Math.max(1, Math.round(photo.width * scale)),
    height: Math.max(1, Math.round(photo.height * scale)),
  }
}
