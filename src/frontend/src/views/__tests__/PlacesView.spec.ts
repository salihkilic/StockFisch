import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import PlacesView from '../PlacesView.vue'
import type { Place } from '@/api/places'

type FetchArgs = [url: string, init?: RequestInit]

let fetchMock: ReturnType<typeof vi.fn<(...args: FetchArgs) => Promise<Response>>>
let wrapper: VueWrapper | undefined

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

/** Answers GET /api/places with the current list, and each other request with the next queued answer. */
function serve(list: () => Place[], answers: Response[] = []) {
  fetchMock = vi.fn<(...args: FetchArgs) => Promise<Response>>(async (_url, init) => {
    if (init?.method && init.method !== 'GET') {
      const next = answers.shift()
      if (!next) throw new Error(`Unexpected ${init.method}`)
      return next
    }
    return json(list())
  })
  vi.stubGlobal('fetch', fetchMock)
}

const place = (id: number, name: string, pieces = 0): Place => ({ id, name, pieces })

async function mountView() {
  wrapper = mount(PlacesView, { attachTo: document.body })
  await flushPromises()
  return wrapper
}

function changes() {
  return fetchMock.mock.calls
    .filter((c) => c[1]?.method && c[1].method !== 'GET')
    .map((c) => [c[1]!.method, c[0], c[1]!.body ?? null])
}

function listings() {
  return fetchMock.mock.calls.filter((c) => !c[1]?.method || c[1].method === 'GET').length
}

function row(view: VueWrapper, name: string) {
  const found = view
    .findAll('[data-testid="place-row"]')
    .find((r) => r.get('[data-testid="place-row-name"]').text() === name)
  if (!found) throw new Error(`No row for ${name}`)
  return found
}

const has = (view: VueWrapper, testId: string) => view.find(`[data-testid="${testId}"]`).exists()
const value = (view: VueWrapper, testId: string) =>
  (view.get(`[data-testid="${testId}"]`).element as HTMLInputElement).value

beforeEach(() => {
  vi.unstubAllGlobals()
})

afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
})

describe('PlacesView', () => {
  it('shows "No places yet." when there are none', async () => {
    serve(() => [])
    const view = await mountView()
    expect(view.get('[data-testid="places-empty"]').text()).toBe('No places yet.')
    expect(view.findAll('[data-testid="place-row"]')).toHaveLength(0)
  })

  it('shows rows in server order and no empty message', async () => {
    serve(() => [place(2, 'box 2'), place(1, 'Box 3', 1230), place(3, 'Ölkiste')])
    const view = await mountView()
    expect(view.findAll('[data-testid="place-row-name"]').map((n) => n.text())).toEqual([
      'box 2',
      'Box 3',
      'Ölkiste',
    ])
    expect(has(view, 'places-empty')).toBe(false)
  })

  it('a successful add sends the name as typed, clears the field and reloads', async () => {
    let list: Place[] = []
    serve(() => list, [json(place(1, 'Box 3'), 201)])
    const view = await mountView()
    await view.get('[data-testid="place-name"]').setValue(' Box 3 ')
    list = [place(1, 'Box 3')]
    await view.get('[data-testid="place-form"]').trigger('submit')
    await flushPromises()

    expect(changes()).toEqual([['POST', '/api/places', JSON.stringify({ name: ' Box 3 ' })]])
    expect(value(view, 'place-name')).toBe('')
    expect(listings()).toBe(2)
    expect(row(view, 'Box 3').exists()).toBe(true)
  })

  it('a refusal shows the errors in order and keeps the text', async () => {
    serve(
      () => [place(1, 'Box 3')],
      [
        json(
          {
            errors: [
              { code: 'placeNameTaken', message: 'There is already a place named "Box 3".' },
              { code: 'placeNameTooLong', message: 'A place name has at most 100 characters.' },
            ],
          },
          409,
        ),
      ],
    )
    const view = await mountView()
    await view.get('[data-testid="place-name"]').setValue('box 3')
    await view.get('[data-testid="place-form"]').trigger('submit')
    await flushPromises()

    const errors = view.findAll('[data-testid="place-form-error"]')
    expect(errors.map((e) => e.attributes('data-code'))).toEqual([
      'placeNameTaken',
      'placeNameTooLong',
    ])
    expect(errors[0]!.text()).toBe('There is already a place named "Box 3".')
    expect(value(view, 'place-name')).toBe('box 3')
  })

  it('rename opens the form with the current name, saves and reloads', async () => {
    let list = [place(1, 'Box 3')]
    serve(() => list, [json(place(1, 'Bin 3'))])
    const view = await mountView()
    await row(view, 'Box 3').get('[data-testid="place-row-rename"]').trigger('click')
    expect(value(view, 'place-edit-name')).toBe('Box 3')

    await view.get('[data-testid="place-edit-name"]').setValue('Bin 3')
    list = [place(1, 'Bin 3')]
    await view.get('[data-testid="place-edit-form"]').trigger('submit')
    await flushPromises()

    expect(changes()).toEqual([['PUT', '/api/places/1', JSON.stringify({ name: 'Bin 3' })]])
    expect(has(view, 'place-edit-form')).toBe(false)
    expect(row(view, 'Bin 3').exists()).toBe(true)
  })

  it('rename cancel sends nothing; a refused rename keeps the form and the text', async () => {
    serve(
      () => [place(1, 'Box 3'), place(2, 'Bulk')],
      [json({ errors: [{ code: 'placeNameTaken', message: 'Taken.' }] }, 409)],
    )
    const view = await mountView()
    await row(view, 'Bulk').get('[data-testid="place-row-rename"]').trigger('click')
    await view.get('[data-testid="place-edit-cancel"]').trigger('click')
    expect(has(view, 'place-edit-form')).toBe(false)
    expect(changes()).toEqual([])

    await row(view, 'Bulk').get('[data-testid="place-row-rename"]').trigger('click')
    await view.get('[data-testid="place-edit-name"]').setValue('box 3')
    await view.get('[data-testid="place-edit-form"]').trigger('submit')
    await flushPromises()
    expect(view.get('[data-testid="place-edit-error"]').attributes('data-code')).toBe(
      'placeNameTaken',
    )
    expect(value(view, 'place-edit-name')).toBe('box 3')
  })

  it('a rename answered with 404 closes the form, shows place-gone and reloads', async () => {
    let list = [place(1, 'Box 3')]
    serve(() => list, [json({ errors: [{ code: 'placeGone', message: 'Gone.' }] }, 404)])
    const view = await mountView()
    await row(view, 'Box 3').get('[data-testid="place-row-rename"]').trigger('click')
    list = []
    await view.get('[data-testid="place-edit-form"]').trigger('submit')
    await flushPromises()
    expect(has(view, 'place-edit-form')).toBe(false)
    expect(has(view, 'place-gone')).toBe(true)
    expect(has(view, 'places-empty')).toBe(true)
  })

  it('remove of an empty place asks naming it; cancel sends nothing; yes sends DELETE and reloads', async () => {
    let list = [place(1, 'Box 3')]
    serve(() => list, [new Response(null, { status: 204 })])
    const view = await mountView()
    await row(view, 'Box 3').get('[data-testid="place-row-remove"]').trigger('click')
    await flushPromises()
    expect(view.get('[data-testid="place-remove-question"]').text()).toContain('Box 3')

    await view.get('[data-testid="place-remove-cancel"]').trigger('click')
    expect(has(view, 'place-remove-confirm')).toBe(false)
    expect(changes()).toEqual([])

    await row(view, 'Box 3').get('[data-testid="place-row-remove"]').trigger('click')
    await flushPromises()
    list = []
    await view.get('[data-testid="place-remove-yes"]').trigger('click')
    await flushPromises()
    expect(changes()).toEqual([['DELETE', '/api/places/1', null]])
    expect(has(view, 'place-remove-confirm')).toBe(false)
    expect(has(view, 'places-empty')).toBe(true)
  })

  it('remove of a place with pieces shows the refusal and asks nothing', async () => {
    let list = [place(1, 'Box 3')]
    serve(() => list)
    const view = await mountView()
    list = [place(1, 'Box 3', 1230)]
    await row(view, 'Box 3').get('[data-testid="place-row-remove"]').trigger('click')
    await flushPromises()

    expect(view.get('[data-testid="place-remove-refused"]').text()).toBe(
      '"Box 3" still holds 1,230 pieces, so it can\'t be removed.',
    )
    expect(has(view, 'place-remove-confirm')).toBe(false)
    expect(changes()).toEqual([])

    await row(view, 'Box 3').get('[data-testid="place-row-rename"]').trigger('click')
    expect(has(view, 'place-remove-refused')).toBe(false)
  })

  it('a 409 to the confirmed remove closes the question and shows the server message', async () => {
    serve(
      () => [place(1, 'Box 3')],
      [
        json(
          {
            errors: [
              {
                code: 'placeNotEmpty',
                message: '"Box 3" still holds 5 pieces, so it can\'t be removed.',
                pieces: 5,
              },
            ],
          },
          409,
        ),
      ],
    )
    const view = await mountView()
    await row(view, 'Box 3').get('[data-testid="place-row-remove"]').trigger('click')
    await flushPromises()
    await view.get('[data-testid="place-remove-yes"]').trigger('click')
    await flushPromises()
    expect(has(view, 'place-remove-confirm')).toBe(false)
    expect(view.get('[data-testid="place-remove-refused"]').text()).toBe(
      '"Box 3" still holds 5 pieces, so it can\'t be removed.',
    )
  })

  it('remove of a place gone in the meantime shows place-gone', async () => {
    let list = [place(1, 'Box 3')]
    serve(() => list)
    const view = await mountView()
    list = []
    await row(view, 'Box 3').get('[data-testid="place-row-remove"]').trigger('click')
    await flushPromises()
    expect(has(view, 'place-gone')).toBe(true)
    expect(has(view, 'place-remove-confirm')).toBe(false)
  })

  it('opening rename closes an open question and vice versa', async () => {
    serve(() => [place(1, 'Box 3'), place(2, 'Bulk')])
    const view = await mountView()
    await row(view, 'Box 3').get('[data-testid="place-row-remove"]').trigger('click')
    await flushPromises()
    await row(view, 'Bulk').get('[data-testid="place-row-rename"]').trigger('click')
    expect(has(view, 'place-remove-confirm')).toBe(false)
    expect(view.findAll('[data-testid="place-edit-form"]')).toHaveLength(1)

    await row(view, 'Box 3').get('[data-testid="place-row-remove"]').trigger('click')
    await flushPromises()
    expect(has(view, 'place-edit-form')).toBe(false)
    expect(view.findAll('[data-testid="place-remove-confirm"]')).toHaveLength(1)
  })
})
