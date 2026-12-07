import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import PartsView from '../PartsView.vue'
import type { Part } from '@/api/parts'

type FetchArgs = [url: string, init?: RequestInit]

let fetchMock: ReturnType<typeof vi.fn<(...args: FetchArgs) => Promise<Response>>>
let wrapper: VueWrapper | undefined

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

/** Answers GET /api/parts with the current list, and each POST with the next queued answer. */
function serve(list: () => Part[], posts: Array<Response | Promise<Response>> = []) {
  fetchMock = vi.fn<(...args: FetchArgs) => Promise<Response>>(async (_url, init) => {
    if (init?.method === 'POST') {
      const next = posts.shift()
      if (!next) throw new Error('Unexpected POST')
      return next
    }
    return json(list())
  })
  vi.stubGlobal('fetch', fetchMock)
}

function sentForm(): FormData {
  const call = fetchMock.mock.calls.find((c) => c[1]?.method === 'POST')
  return call![1]!.body as FormData
}

/** Puts a chosen file in a jsdom file input, which is cleared by setting its value to ''. */
function chooseFile(input: HTMLInputElement, file: File) {
  let files: File[] = [file]
  Object.defineProperty(input, 'files', { configurable: true, get: () => files })
  Object.defineProperty(input, 'value', {
    configurable: true,
    get: () => (files.length > 0 ? `C:\\fakepath\\${files[0]!.name}` : ''),
    set: (value: string) => {
      if (value === '') files = []
    },
  })
}

async function mountView() {
  wrapper = mount(PartsView, { attachTo: document.body })
  await flushPromises()
  return wrapper
}

function inputValue(view: VueWrapper, testId: string) {
  return (view.get(`[data-testid="${testId}"]`).element as HTMLInputElement).value
}

const part = (
  id: number,
  articleNumber: string,
  name: string,
  photo: Part['photo'] = null,
): Part => ({
  id,
  articleNumber,
  name,
  photo,
})

beforeEach(() => {
  vi.unstubAllGlobals()
})

afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
})

describe('PartsView', () => {
  it('shows "No parts yet." and no rows when the catalogue is empty', async () => {
    serve(() => [])
    const view = await mountView()

    expect(view.get('[data-testid="parts-empty"]').text()).toBe('No parts yet.')
    expect(view.find('[data-testid="parts-list"]').exists()).toBe(true)
    expect(view.findAll('[data-testid="part-row"]')).toHaveLength(0)
  })

  it('shows rows in server order, without an image for a part without a photo', async () => {
    serve(() => [
      part(2, '35a', 'Bolt', { width: 800, height: 600, version: 3 }),
      part(1, '130593', 'Spring'),
    ])
    const view = await mountView()

    const rows = view.findAll('[data-testid="part-row"]')
    expect(rows.map((r) => r.get('[data-testid="part-row-number"]').text())).toEqual([
      '35a',
      '130593',
    ])
    expect(rows.map((r) => r.get('[data-testid="part-row-name"]').text())).toEqual([
      'Bolt',
      'Spring',
    ])
    expect(rows[0]!.get('[data-testid="part-row-photo"]').attributes('src')).toBe(
      '/api/parts/2/thumbnail?v=3',
    )
    expect(rows[1]!.find('[data-testid="part-row-photo"]').exists()).toBe(false)
    expect(view.find('[data-testid="parts-empty"]').exists()).toBe(false)
  })

  it('sizes photos to fit within 64 x 64, never enlarged', async () => {
    serve(() => [
      part(1, '1', 'Wide', { width: 800, height: 600, version: 0 }),
      part(2, '2', 'Tall', { width: 300, height: 900, version: 0 }),
      part(3, '3', 'Small', { width: 40, height: 30, version: 0 }),
      part(4, '4', 'Thin', { width: 1000, height: 1, version: 0 }),
    ])
    const view = await mountView()

    const sizes = view
      .findAll('[data-testid="part-row-photo"]')
      .map((img) => [img.attributes('width'), img.attributes('height')])
    expect(sizes).toEqual([
      ['64', '48'],
      ['21', '64'],
      ['40', '30'],
      ['64', '1'],
    ])
  })

  it('sends the fields as typed', async () => {
    serve(() => [], [json(part(1, '35a', 'Bolt'), 201)])
    const view = await mountView()

    await view.get('[data-testid="part-article-number"]').setValue(' 35a ')
    await view.get('[data-testid="part-name"]').setValue('Bolt')
    await view.get('[data-testid="part-form"]').trigger('submit')
    await flushPromises()

    const body = sentForm()
    expect(body.get('articleNumber')).toBe(' 35a ')
    expect(body.get('name')).toBe('Bolt')
    expect(body.get('photo')).toBeNull()
  })

  it('shows both errors of a 409 in order and keeps what was typed', async () => {
    serve(
      () => [part(1, '35A', 'Bolt')],
      [
        json(
          {
            errors: [
              {
                code: 'articleNumberTaken',
                message: 'Article number "35A" is already in the catalogue: Bolt.',
                existingPart: { articleNumber: '35A', name: 'Bolt' },
              },
              { code: 'nameRequired', message: 'Name is required.' },
            ],
          },
          409,
        ),
      ],
    )
    const view = await mountView()

    await view.get('[data-testid="part-article-number"]').setValue('35a')
    await view.get('[data-testid="part-name"]').setValue('  ')
    await view.get('[data-testid="part-form"]').trigger('submit')
    await flushPromises()

    const errors = view.findAll('[data-testid="part-form-error"]')
    expect(errors.map((e) => e.attributes('data-code'))).toEqual([
      'articleNumberTaken',
      'nameRequired',
    ])
    expect(errors.map((e) => e.text())).toEqual([
      'Article number "35A" is already in the catalogue: Bolt.',
      'Name is required.',
    ])
    expect(inputValue(view, 'part-article-number')).toBe('35a')
    expect(inputValue(view, 'part-name')).toBe('  ')
  })

  it('clears the file input when the photo is refused', async () => {
    serve(
      () => [],
      [
        json(
          {
            errors: [
              { code: 'photoType', message: 'Only JPEG, PNG and WebP photos are accepted.' },
            ],
          },
          400,
        ),
      ],
    )
    const view = await mountView()
    const input = view.get('[data-testid="part-photo"]').element as HTMLInputElement
    chooseFile(input, new File(['hello'], 'notes.txt', { type: 'text/plain' }))

    await view.get('[data-testid="part-form"]').trigger('submit')
    await flushPromises()

    expect((sentForm().get('photo') as File).name).toBe('notes.txt')
    expect(input.files).toHaveLength(0)
    expect(view.get('[data-testid="part-form-error"]').attributes('data-code')).toBe('photoType')
  })

  it('keeps the chosen file when only the name is refused', async () => {
    serve(
      () => [],
      [json({ errors: [{ code: 'nameRequired', message: 'Name is required.' }] }, 400)],
    )
    const view = await mountView()
    const input = view.get('[data-testid="part-photo"]').element as HTMLInputElement
    chooseFile(input, new File(['png'], 'bolt.png', { type: 'image/png' }))

    await view.get('[data-testid="part-form"]').trigger('submit')
    await flushPromises()

    expect(view.get('[data-testid="part-photo"]').element).toBe(input)
    expect(input.files).toHaveLength(1)
    expect(input.files![0]!.name).toBe('bolt.png')
  })

  it('shows one unexpected error on any other failure', async () => {
    serve(() => [], [new Response('oops', { status: 500 })])
    const view = await mountView()

    await view.get('[data-testid="part-form"]').trigger('submit')
    await flushPromises()

    const errors = view.findAll('[data-testid="part-form-error"]')
    expect(errors).toHaveLength(1)
    expect(errors[0]!.attributes('data-code')).toBe('unexpected')
  })

  it('removes the errors when sent again, and after saving clears the form and reloads the list', async () => {
    const saved: Part[] = []
    let answerSecond: (r: Response) => void = () => {}
    const second = new Promise<Response>((resolve) => (answerSecond = resolve))
    serve(
      () => saved,
      [json({ errors: [{ code: 'nameRequired', message: 'Name is required.' }] }, 400), second],
    )
    const view = await mountView()
    const input = view.get('[data-testid="part-photo"]').element as HTMLInputElement
    chooseFile(input, new File(['png'], 'bolt.png', { type: 'image/png' }))

    await view.get('[data-testid="part-article-number"]').setValue('35A')
    await view.get('[data-testid="part-form"]').trigger('submit')
    await flushPromises()
    expect(view.findAll('[data-testid="part-form-error"]')).toHaveLength(1)

    // The second answer is held back, to see the errors go as soon as the form is sent.
    await view.get('[data-testid="part-name"]').setValue('Bolt')
    await view.get('[data-testid="part-form"]').trigger('submit')
    await flushPromises()
    expect(view.findAll('[data-testid="part-form-error"]')).toHaveLength(0)

    const added = part(1, '35A', 'Bolt', { width: 40, height: 30, version: 0 })
    saved.push(added)
    answerSecond(json(added, 201))
    await flushPromises()

    expect(view.findAll('[data-testid="part-form-error"]')).toHaveLength(0)
    expect(inputValue(view, 'part-article-number')).toBe('')
    expect(inputValue(view, 'part-name')).toBe('')
    expect(input.files).toHaveLength(0)
    const rows = view.findAll('[data-testid="part-row"]')
    expect(rows).toHaveLength(1)
    expect(rows[0]!.get('[data-testid="part-row-number"]').text()).toBe('35A')
    expect(view.find('[data-testid="parts-empty"]').exists()).toBe(false)
  })
})
