import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createMemoryHistory, createRouter, type Router } from 'vue-router'
import PartView from '../PartView.vue'
import type { PartDetail } from '@/api/counts'

type FetchArgs = [url: string, init?: RequestInit]

let fetchMock: ReturnType<typeof vi.fn<(...args: FetchArgs) => Promise<Response>>>
let wrapper: VueWrapper | undefined
let current: PartDetail | null

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

const gone = (code: string) => json({ errors: [{ code, message: `${code} message` }] }, 404)

/** Answers GET /api/parts/{id} with the current part (404 when null), and each PUT with the next queued answer. */
function serve(answers: Response[] = []) {
  fetchMock = vi.fn<(...args: FetchArgs) => Promise<Response>>(async (_url, init) => {
    if (init?.method === 'PUT') {
      const next = answers.shift()
      if (!next) throw new Error('Unexpected PUT')
      return next
    }
    return current ? json(current) : gone('partGone')
  })
  vi.stubGlobal('fetch', fetchMock)
}

const detail = (places: Array<[number, string, number]>): PartDetail => ({
  id: 5,
  articleNumber: '30147',
  name: 'Bolt',
  photo: null,
  total: places.reduce((sum, p) => sum + p[2], 0),
  places: places.map(([placeId, name, count]) => ({ placeId, name, count })),
})

async function mountView(path = '/parts/5'): Promise<[VueWrapper, Router]> {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/parts/:id(\\d+)', component: PartView }],
  })
  await router.push(path)
  await router.isReady()
  wrapper = mount(PartView, { attachTo: document.body, global: { plugins: [router] } })
  await flushPromises()
  return [wrapper, router]
}

const has = (view: VueWrapper, testId: string) => view.find(`[data-testid="${testId}"]`).exists()

function row(view: VueWrapper, name: string) {
  const found = view
    .findAll('[data-testid="part-place-row"]')
    .find((r) => r.get('[data-testid="part-place-name"]').text() === name)
  if (!found) throw new Error(`No row for ${name}`)
  return found
}

const rows = (view: VueWrapper) =>
  view
    .findAll('[data-testid="part-place-row"]')
    .map((r) => [
      r.get('[data-testid="part-place-name"]').text(),
      r.get('[data-testid="part-place-count"]').text(),
    ])

beforeEach(() => {
  vi.unstubAllGlobals()
})

afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
})

describe('PartView', () => {
  it('shows the part, its total and its places in server order', async () => {
    current = detail([
      [2, 'Bulk storage', 1200],
      [1, 'Sorting box 3', 30],
    ])
    serve()
    const [view] = await mountView()

    expect(view.get('[data-testid="part-view-number"]').text()).toBe('30147')
    expect(view.get('[data-testid="part-view-name"]').text()).toBe('Bolt')
    expect(view.get('[data-testid="part-view-total"]').text()).toBe('1,230')
    expect(rows(view)).toEqual([
      ['Bulk storage', '1,200'],
      ['Sorting box 3', '30'],
    ])
    expect(has(view, 'part-view-no-places')).toBe(false)
    expect(fetchMock.mock.calls[0]![0]).toBe('/api/parts/5')
  })

  it('a part in no place shows total 0 and part-view-no-places', async () => {
    current = detail([])
    serve()
    const [view] = await mountView()
    expect(view.get('[data-testid="part-view-total"]').text()).toBe('0')
    expect(has(view, 'part-view-no-places')).toBe(true)
    expect(has(view, 'part-place-row')).toBe(false)
  })

  it('an unknown part shows only part-view-missing', async () => {
    current = null
    serve()
    const [view] = await mountView('/parts/99')
    expect(has(view, 'part-view-missing')).toBe(true)
    expect(has(view, 'part-view')).toBe(false)
  })

  it('loads again when the id changes', async () => {
    current = detail([])
    serve()
    const [view, router] = await mountView()
    current = { ...detail([[1, 'Box', 3]]), id: 6, articleNumber: '35A' }
    await router.push('/parts/6')
    await flushPromises()
    expect(fetchMock.mock.calls.map((c) => c[0])).toEqual(['/api/parts/5', '/api/parts/6'])
    expect(view.get('[data-testid="part-view-number"]').text()).toBe('35A')
  })

  it('set opens a form with the current count; cancel sends nothing', async () => {
    current = detail([[1, 'Box', 1230]])
    serve()
    const [view] = await mountView()
    await row(view, 'Box').get('[data-testid="part-place-set"]').trigger('click')
    expect(
      (view.get('[data-testid="part-place-new-count"]').element as HTMLInputElement).value,
    ).toBe('1230')
    await view.get('[data-testid="part-place-cancel"]').trigger('click')
    expect(has(view, 'part-place-form')).toBe(false)
    expect(fetchMock.mock.calls.filter((c) => c[1]?.method === 'PUT')).toHaveLength(0)
  })

  it('a correction updates the total and the row; a set to 0 removes the row', async () => {
    current = detail([
      [1, 'Box', 30],
      [2, 'Bulk', 200],
    ])
    serve([
      json(
        detail([
          [1, 'Box', 25],
          [2, 'Bulk', 200],
        ]),
      ),
      json(detail([[1, 'Box', 25]])),
    ])
    const [view] = await mountView()

    await row(view, 'Box').get('[data-testid="part-place-set"]').trigger('click')
    await view.get('[data-testid="part-place-new-count"]').setValue(' 25 ')
    await view.get('[data-testid="part-place-form"]').trigger('submit')
    await flushPromises()
    const put = fetchMock.mock.calls.find((c) => c[1]?.method === 'PUT')!
    expect(put[0]).toBe('/api/counts/5/1')
    expect(JSON.parse(put[1]!.body as string)).toEqual({ count: ' 25 ' })
    expect(has(view, 'part-place-form')).toBe(false)
    expect(view.get('[data-testid="part-view-total"]').text()).toBe('225')
    expect(rows(view)).toEqual([
      ['Box', '25'],
      ['Bulk', '200'],
    ])

    await row(view, 'Bulk').get('[data-testid="part-place-set"]').trigger('click')
    await view.get('[data-testid="part-place-new-count"]').setValue('0')
    await view.get('[data-testid="part-place-form"]').trigger('submit')
    await flushPromises()
    expect(rows(view)).toEqual([['Box', '25']])
    expect(view.get('[data-testid="part-view-total"]').text()).toBe('25')
  })

  it('a refusal keeps the form open with the text and shows the error', async () => {
    current = detail([[1, 'Box', 30]])
    serve([
      json(
        {
          errors: [
            { code: 'setCountInvalid', message: 'Enter a whole number from 0 to 1,000,000.' },
          ],
        },
        400,
      ),
    ])
    const [view] = await mountView()
    await row(view, 'Box').get('[data-testid="part-place-set"]').trigger('click')
    await view.get('[data-testid="part-place-new-count"]').setValue('1,000')
    await view.get('[data-testid="part-place-form"]').trigger('submit')
    await flushPromises()

    const error = view.get('[data-testid="part-place-error"]')
    expect(error.attributes('data-code')).toBe('setCountInvalid')
    expect(error.text()).toBe('Enter a whole number from 0 to 1,000,000.')
    expect(
      (view.get('[data-testid="part-place-new-count"]').element as HTMLInputElement).value,
    ).toBe('1,000')
    expect(view.get('[data-testid="part-view-total"]').text()).toBe('30')
  })

  it('a placeGone answer closes the form, shows part-view-message and reloads the part', async () => {
    current = detail([
      [1, 'Box', 30],
      [2, 'Bulk', 200],
    ])
    serve([gone('placeGone')])
    const [view] = await mountView()
    await row(view, 'Box').get('[data-testid="part-place-set"]').trigger('click')
    current = detail([[2, 'Bulk', 200]])
    await view.get('[data-testid="part-place-form"]').trigger('submit')
    await flushPromises()

    expect(has(view, 'part-place-form')).toBe(false)
    expect(has(view, 'part-view-message')).toBe(true)
    expect(rows(view)).toEqual([['Bulk', '200']])

    await row(view, 'Bulk').get('[data-testid="part-place-set"]').trigger('click')
    expect(has(view, 'part-view-message')).toBe(false)
  })

  it('a partGone answer shows only part-view-missing', async () => {
    current = detail([[1, 'Box', 30]])
    serve([gone('partGone')])
    const [view] = await mountView()
    await row(view, 'Box').get('[data-testid="part-place-set"]').trigger('click')
    await view.get('[data-testid="part-place-form"]').trigger('submit')
    await flushPromises()
    expect(has(view, 'part-view-missing')).toBe(true)
    expect(has(view, 'part-view')).toBe(false)
  })
})
