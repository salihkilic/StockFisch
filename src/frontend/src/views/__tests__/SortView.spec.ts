import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, RouterLinkStub, type VueWrapper } from '@vue/test-utils'
import SortView from '../SortView.vue'
import type { Part } from '@/api/parts'
import type { Place } from '@/api/places'
import { resetSortState, sortState } from '@/api/sortState'

type FetchArgs = [url: string, init?: RequestInit]

let fetchMock: ReturnType<typeof vi.fn<(...args: FetchArgs) => Promise<Response>>>
let wrapper: VueWrapper | undefined
let places: Place[]
let parts: Part[]

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

/** Answers the lists with the current places and parts, and each POST with the next queued answer. */
function serve(answers: Response[] = []) {
  fetchMock = vi.fn<(...args: FetchArgs) => Promise<Response>>(async (url, init) => {
    if (init?.method === 'POST') {
      const next = answers.shift()
      if (!next) throw new Error('Unexpected POST')
      return next
    }
    if (url === '/api/places') return json(places)
    if (url === '/api/parts') return json(parts)
    throw new Error(`Unexpected ${url}`)
  })
  vi.stubGlobal('fetch', fetchMock)
}

const place = (id: number, name: string): Place => ({ id, name, pieces: 0 })
const part = (id: number, articleNumber: string, name: string): Part => ({
  id,
  articleNumber,
  name,
  photo: null,
  total: 0,
})

async function mountView() {
  wrapper = mount(SortView, {
    attachTo: document.body,
    global: { stubs: { RouterLink: RouterLinkStub } },
  })
  await flushPromises()
  return wrapper
}

const has = (view: VueWrapper, testId: string) => view.find(`[data-testid="${testId}"]`).exists()
const value = (view: VueWrapper, testId: string) =>
  (view.get(`[data-testid="${testId}"]`).element as HTMLInputElement).value
const matchNumbers = (view: VueWrapper) =>
  view.findAll('[data-testid="sort-match-number"]').map((m) => m.text())

function posted() {
  return fetchMock.mock.calls
    .filter((c) => c[1]?.method === 'POST')
    .map((c) => JSON.parse(c[1]!.body as string))
}

async function pickPart(view: VueWrapper, findText: string, articleNumber: string) {
  await view.get('[data-testid="sort-find"]').setValue(findText)
  const match = view
    .findAll('[data-testid="sort-match"]')
    .find((m) => m.get('[data-testid="sort-match-number"]').text() === articleNumber)!
  await match.trigger('click')
}

beforeEach(() => {
  vi.unstubAllGlobals()
  sessionStorage.clear()
  resetSortState()
  places = [place(1, 'Box 2'), place(2, 'Sorting box 3')]
  parts = [part(10, '30147', 'Bolt'), part(11, '31982', 'Spring cam'), part(12, '35A', 'Lever')]
})

afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
})

describe('SortView', () => {
  it('with no places shows only sort-no-places with a link to the places', async () => {
    places = []
    serve()
    const view = await mountView()
    expect(has(view, 'sort-no-places')).toBe(true)
    expect(has(view, 'sort-form')).toBe(false)
    expect(view.getComponent(RouterLinkStub).props('to')).toBe('/places')
  })

  it('lists the places after an empty option', async () => {
    serve()
    const view = await mountView()
    const options = view.findAll('[data-testid="sort-place"] option')
    expect(options.map((o) => [o.attributes('value'), o.text()])).toEqual([
      ['', 'Pick a place'],
      ['1', 'Box 2'],
      ['2', 'Sorting box 3'],
    ])
    expect(value(view, 'sort-place')).toBe('')
  })

  it('finds parts by article number or name ignoring case and end spaces', async () => {
    serve()
    const view = await mountView()
    const find = view.get('[data-testid="sort-find"]')

    await find.setValue('   ')
    expect(has(view, 'sort-matches')).toBe(false)
    expect(has(view, 'sort-no-match')).toBe(false)

    await find.setValue(' 3014 ')
    expect(matchNumbers(view)).toEqual(['30147'])

    await find.setValue('CAM')
    expect(matchNumbers(view)).toEqual(['31982'])

    await find.setValue('3')
    expect(matchNumbers(view)).toEqual(['30147', '31982', '35A'])

    await find.setValue('xyz')
    expect(has(view, 'sort-matches')).toBe(false)
    expect(view.get('[data-testid="sort-no-match"]').text()).toBe('No part matches.')
  })

  it('picking hides the matches; typing again drops the picked part', async () => {
    serve()
    const view = await mountView()
    await pickPart(view, 'bolt', '30147')
    expect(view.get('[data-testid="sort-picked"]').text()).toContain('30147')
    expect(view.get('[data-testid="sort-picked"]').text()).toContain('Bolt')
    expect(has(view, 'sort-matches')).toBe(false)

    await view.get('[data-testid="sort-find"]').setValue('bol')
    expect(has(view, 'sort-picked')).toBe(false)
    expect(matchNumbers(view)).toEqual(['30147'])
  })

  it('a successful add shows the confirmation, clears find, part and count, keeps the place', async () => {
    serve([
      json({
        partId: 10,
        articleNumber: '30147',
        placeId: 2,
        placeName: 'Sorting box 3',
        count: 1230,
      }),
    ])
    const view = await mountView()
    await view.get('[data-testid="sort-place"]').setValue('2')
    await pickPart(view, '301', '30147')
    await view.get('[data-testid="sort-count"]').setValue(' 30 ')
    await view.get('[data-testid="sort-form"]').trigger('submit')
    await flushPromises()

    expect(posted()).toEqual([{ placeId: 2, partId: 10, count: ' 30 ' }])
    expect(view.get('[data-testid="sort-added"]').text()).toBe('30147 in Sorting box 3: now 1,230')
    expect(value(view, 'sort-find')).toBe('')
    expect(value(view, 'sort-count')).toBe('')
    expect(has(view, 'sort-picked')).toBe(false)
    expect(value(view, 'sort-place')).toBe('2')
    expect(sortState.placeId).toBe(2)
  })

  it('a refusal shows every error in order and keeps everything typed and picked', async () => {
    serve([
      json(
        {
          errors: [
            { code: 'placeRequired', message: 'A place must be picked.' },
            { code: 'partRequired', message: 'A part must be picked.' },
            { code: 'addCountInvalid', message: 'Enter a whole number from 1 to 100,000.' },
          ],
        },
        400,
      ),
    ])
    const view = await mountView()
    await view.get('[data-testid="sort-find"]').setValue('bo')
    await view.get('[data-testid="sort-count"]').setValue('1,000')
    await view.get('[data-testid="sort-form"]').trigger('submit')
    await flushPromises()

    expect(posted()).toEqual([{ placeId: null, partId: null, count: '1,000' }])
    expect(
      view.findAll('[data-testid="sort-error"]').map((e) => e.attributes('data-code')),
    ).toEqual(['placeRequired', 'partRequired', 'addCountInvalid'])
    expect(value(view, 'sort-find')).toBe('bo')
    expect(value(view, 'sort-count')).toBe('1,000')
    expect(has(view, 'sort-added')).toBe(false)
  })

  it('a refusal after a success removes the confirmation and keeps the picked part', async () => {
    serve([
      json({ partId: 10, articleNumber: '30147', placeId: 1, placeName: 'Box 2', count: 5 }),
      json({ errors: [{ code: 'countOverLimit', message: 'Over.', current: 999990 }] }, 409),
    ])
    const view = await mountView()
    await view.get('[data-testid="sort-place"]').setValue('1')
    await pickPart(view, 'bolt', '30147')
    await view.get('[data-testid="sort-count"]').setValue('5')
    await view.get('[data-testid="sort-form"]').trigger('submit')
    await flushPromises()
    await pickPart(view, 'bolt', '30147')
    await view.get('[data-testid="sort-count"]').setValue('11')
    await view.get('[data-testid="sort-form"]').trigger('submit')
    await flushPromises()

    expect(has(view, 'sort-added')).toBe(false)
    expect(view.get('[data-testid="sort-error"]').attributes('data-code')).toBe('countOverLimit')
    expect(has(view, 'sort-picked')).toBe(true)
    expect(value(view, 'sort-count')).toBe('11')
  })

  it('a placeGone answer reloads the places and clears the picked place', async () => {
    serve([json({ errors: [{ code: 'placeGone', message: 'This place no longer exists.' }] }, 404)])
    const view = await mountView()
    await view.get('[data-testid="sort-place"]').setValue('2')
    await pickPart(view, 'bolt', '30147')
    await view.get('[data-testid="sort-count"]').setValue('5')
    places = [place(1, 'Box 2')]
    await view.get('[data-testid="sort-form"]').trigger('submit')
    await flushPromises()

    expect(view.findAll('[data-testid="sort-place"] option').map((o) => o.text())).toEqual([
      'Pick a place',
      'Box 2',
    ])
    expect(value(view, 'sort-place')).toBe('')
    expect(view.get('[data-testid="sort-error"]').attributes('data-code')).toBe('placeGone')
    expect(has(view, 'sort-picked')).toBe(true)
    expect(value(view, 'sort-count')).toBe('5')
  })

  it('a placeGone answer with no places left shows sort-no-places', async () => {
    places = [place(1, 'Box 2')]
    serve([json({ errors: [{ code: 'placeGone', message: 'Gone.' }] }, 404)])
    const view = await mountView()
    await view.get('[data-testid="sort-place"]').setValue('1')
    places = []
    await view.get('[data-testid="sort-form"]').trigger('submit')
    await flushPromises()
    expect(has(view, 'sort-no-places')).toBe(true)
    expect(has(view, 'sort-form')).toBe(false)
  })

  it('a partGone answer reloads the parts and drops the picked part, keeping find and count', async () => {
    serve([json({ errors: [{ code: 'partGone', message: 'This part no longer exists.' }] }, 404)])
    const view = await mountView()
    await view.get('[data-testid="sort-place"]').setValue('1')
    await pickPart(view, '30147', '30147')
    await view.get('[data-testid="sort-count"]').setValue('5')
    parts = parts.filter((p) => p.id !== 10)
    await view.get('[data-testid="sort-form"]').trigger('submit')
    await flushPromises()

    expect(has(view, 'sort-picked')).toBe(false)
    expect(value(view, 'sort-find')).toBe('30147')
    expect(value(view, 'sort-count')).toBe('5')
    expect(has(view, 'sort-matches')).toBe(false)
    expect(has(view, 'sort-no-match')).toBe(true)
    expect(view.get('[data-testid="sort-error"]').attributes('data-code')).toBe('partGone')
    expect(value(view, 'sort-place')).toBe('1')
  })

  async function fill(view: VueWrapper) {
    await view.get('[data-testid="sort-place"]').setValue('2')
    await pickPart(view, 'bolt', '30147')
    await view.get('[data-testid="sort-count"]').setValue('5')
  }

  it('remounting restores place, find, picked part and count, without messages', async () => {
    serve()
    let view = await mountView()
    await fill(view)
    view.unmount()
    view = await mountView()
    expect(value(view, 'sort-place')).toBe('2')
    expect(value(view, 'sort-find')).toBe('bolt')
    expect(value(view, 'sort-count')).toBe('5')
    expect(view.get('[data-testid="sort-picked"]').text()).toContain('30147')
    expect(has(view, 'sort-matches')).toBe(false)
    expect(has(view, 'sort-error')).toBe(false)
    expect(has(view, 'sort-added')).toBe(false)
  })

  it('remounting after a successful add shows only the place', async () => {
    serve([
      json({ partId: 1, articleNumber: '30147', placeId: 2, placeName: 'Box 2', count: 30 }),
    ])
    let view = await mountView()
    await fill(view)
    await view.get('[data-testid="sort-form"]').trigger('submit')
    await flushPromises()
    expect(has(view, 'sort-added')).toBe(true)
    view.unmount()
    view = await mountView()
    expect(value(view, 'sort-place')).toBe('2')
    expect(value(view, 'sort-find')).toBe('')
    expect(value(view, 'sort-count')).toBe('')
    expect(has(view, 'sort-picked')).toBe(false)
    expect(has(view, 'sort-added')).toBe(false)
  })

  it('remounting after a refusal keeps picks and text without the error', async () => {
    serve([
      json({ errors: [{ code: 'addCountInvalid', message: 'Bad count.' }] }, 400),
    ])
    let view = await mountView()
    await fill(view)
    await view.get('[data-testid="sort-form"]').trigger('submit')
    await flushPromises()
    expect(has(view, 'sort-error')).toBe(true)
    view.unmount()
    view = await mountView()
    expect(value(view, 'sort-count')).toBe('5')
    expect(has(view, 'sort-picked')).toBe(true)
    expect(has(view, 'sort-error')).toBe(false)
  })

  it('place and find only: remount shows matches, no pick, empty count', async () => {
    serve()
    let view = await mountView()
    await view.get('[data-testid="sort-place"]').setValue('2')
    await view.get('[data-testid="sort-find"]').setValue('bolt')
    view.unmount()
    view = await mountView()
    expect(value(view, 'sort-place')).toBe('2')
    expect(value(view, 'sort-find')).toBe('bolt')
    expect(has(view, 'sort-matches')).toBe(true)
    expect(has(view, 'sort-picked')).toBe(false)
    expect(value(view, 'sort-count')).toBe('')
  })

  it('a kept place that is gone is dropped; the rest stays', async () => {
    serve()
    let view = await mountView()
    await fill(view)
    view.unmount()
    places = [place(1, 'Box 1')]
    serve()
    view = await mountView()
    expect(value(view, 'sort-place')).toBe('')
    expect(has(view, 'sort-picked')).toBe(true)
    expect(value(view, 'sort-count')).toBe('5')
    expect(has(view, 'sort-error')).toBe(false)
  })

  it('a kept part that is gone is dropped with the count', async () => {
    serve()
    let view = await mountView()
    await fill(view)
    view.unmount()
    parts = parts.filter((p) => p.articleNumber !== '30147')
    serve()
    view = await mountView()
    expect(has(view, 'sort-picked')).toBe(false)
    expect(value(view, 'sort-count')).toBe('')
    expect(value(view, 'sort-find')).toBe('bolt')
    expect(value(view, 'sort-place')).toBe('2')
    expect(has(view, 'sort-error')).toBe(false)
  })

  it('after partGone the count stays, and remounting shows find and count', async () => {
    serve([json({ errors: [{ code: 'partGone', message: 'Part gone.' }] }, 404)])
    let view = await mountView()
    await fill(view)
    await view.get('[data-testid="sort-form"]').trigger('submit')
    await flushPromises()
    expect(value(view, 'sort-count')).toBe('5')
    view.unmount()
    view = await mountView()
    expect(value(view, 'sort-find')).toBe('bolt')
    expect(value(view, 'sort-count')).toBe('5')
    expect(has(view, 'sort-picked')).toBe(false)
    expect(has(view, 'sort-error')).toBe(false)
  })
})
