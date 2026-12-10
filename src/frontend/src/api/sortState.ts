import { reactive, watch } from 'vue'

const KEY = 'stockfisch.sort'

export interface SortState {
  placeId: number | null
  find: string
  partId: number | null
  count: string
}

const wholeOrNull = (v: unknown) => (typeof v === 'number' && Number.isInteger(v) ? v : null)
const textOrEmpty = (v: unknown) => (typeof v === 'string' ? v : '')

function read(): SortState {
  let data: Record<string, unknown> = {}
  try {
    const raw = sessionStorage.getItem(KEY)
    const parsed: unknown = raw === null ? null : JSON.parse(raw)
    if (parsed && typeof parsed === 'object') data = parsed as Record<string, unknown>
  } catch {
    data = {}
  }
  return {
    placeId: wholeOrNull(data.placeId),
    find: textOrEmpty(data.find),
    partId: wholeOrNull(data.partId),
    count: textOrEmpty(data.count),
  }
}

/** What the Sort page keeps for this tab while the browser stays open (sessionStorage); never messages. */
export const sortState = reactive<SortState>(read())

watch(
  sortState,
  () => {
    try {
      const { placeId, find, partId, count } = sortState
      sessionStorage.setItem(KEY, JSON.stringify({ placeId, find, partId, count }))
    } catch {
      // Storage blocked or full: the page keeps working with memory only.
    }
  },
  { deep: true, flush: 'sync' },
)

export function resetSortState() {
  sortState.placeId = null
  sortState.find = ''
  sortState.partId = null
  sortState.count = ''
}

export function loadSortState() {
  Object.assign(sortState, read())
}
