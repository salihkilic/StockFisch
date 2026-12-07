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
}

export interface PartError {
  code: string
  message: string
  existingPart?: { articleNumber: string; name: string }
}

export type AddPartResult =
  { kind: 'saved'; part: Part } | { kind: 'refused'; errors: PartError[] } | { kind: 'failed' }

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
