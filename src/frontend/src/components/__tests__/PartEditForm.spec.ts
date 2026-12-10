import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import PartEditForm from '../PartEditForm.vue'
import type { Part } from '@/api/parts'

type FetchArgs = [url: string, init?: RequestInit]

let fetchMock: ReturnType<typeof vi.fn<(...args: FetchArgs) => Promise<Response>>>
let wrapper: VueWrapper<InstanceType<typeof PartEditForm>> | undefined

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

/** Answers each PUT with the next queued answer. */
function serve(answers: Response[]) {
  fetchMock = vi.fn<(...args: FetchArgs) => Promise<Response>>(async () => {
    const next = answers.shift()
    if (!next) throw new Error('Unexpected request')
    return next
  })
  vi.stubGlobal('fetch', fetchMock)
}

function sent(index = 0): { url: string; method: string; body: FormData } {
  const [url, init] = fetchMock.mock.calls[index]!
  return { url, method: init!.method!, body: init!.body as FormData }
}

/** Puts a chosen file in a jsdom file input and tells the form, as choosing in a browser does. */
async function chooseFile(view: VueWrapper, file: File) {
  const input = view.get('[data-testid="part-edit-photo"]')
  let files: File[] = [file]
  Object.defineProperty(input.element, 'files', { configurable: true, get: () => files })
  Object.defineProperty(input.element, 'value', {
    configurable: true,
    get: () => (files.length > 0 ? `C:\\fakepath\\${files[0]!.name}` : ''),
    set: (value: string) => {
      if (value === '') files = []
    },
  })
  await input.trigger('change')
}

const withPhoto: Part = {
  id: 7,
  articleNumber: '35a',
  name: 'Bolt',
  photo: { width: 128, height: 64, version: 2 },
  total: 0,
}
const withoutPhoto: Part = { id: 8, articleNumber: '36', name: 'Nut', photo: null, total: 0 }

function mountForm(part: Part) {
  wrapper = mount(PartEditForm, { props: { part }, attachTo: document.body })
  return wrapper
}

const has = (view: VueWrapper, testId: string) => view.find(`[data-testid="${testId}"]`).exists()
const value = (view: VueWrapper, testId: string) =>
  (view.get(`[data-testid="${testId}"]`).element as HTMLInputElement).value

async function submit(view: VueWrapper) {
  await view.get('[data-testid="part-edit-form"]').trigger('submit')
  await flushPromises()
}

const nameRequired = { code: 'nameRequired', message: 'Name is required.' }
const photoType = { code: 'photoType', message: 'Only JPEG, PNG and WebP photos are accepted.' }

let objectUrls = 0
beforeEach(() => {
  vi.unstubAllGlobals()
  objectUrls = 0
  URL.createObjectURL = vi.fn<typeof URL.createObjectURL>(() => `blob:preview-${++objectUrls}`)
  URL.revokeObjectURL = vi.fn<typeof URL.revokeObjectURL>()
})

afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
})

describe('PartEditForm', () => {
  it('opens with the article number, name and current photo', () => {
    const view = mountForm(withPhoto)

    expect(value(view, 'part-edit-article-number')).toBe('35a')
    expect(value(view, 'part-edit-name')).toBe('Bolt')
    const photo = view.get('[data-testid="part-edit-current-photo"]')
    expect(photo.attributes('src')).toBe('/api/parts/7/thumbnail?v=2')
    expect(has(view, 'part-edit-no-photo')).toBe(false)
    expect(has(view, 'part-edit-photo-remove')).toBe(true)
    expect(has(view, 'part-edit-photo-keep')).toBe(false)
    expect(has(view, 'part-edit-new-photo')).toBe(false)
    expect(view.get('[data-testid="part-edit-photo"]').attributes('type')).toBe('file')
  })

  it('opens with the no-photo marker for a part without a photo', () => {
    const view = mountForm(withoutPhoto)

    expect(has(view, 'part-edit-current-photo')).toBe(false)
    expect(has(view, 'part-edit-no-photo')).toBe(true)
    expect(has(view, 'part-edit-photo-remove')).toBe(false)
    expect(has(view, 'part-edit-photo-keep')).toBe(false)
  })

  it('saves the typed fields and keeps the photo when nothing is done with it', async () => {
    serve([json({ ...withPhoto, name: 'Long bolt' })])
    const view = mountForm(withPhoto)

    await view.get('[data-testid="part-edit-article-number"]').setValue(' 35A ')
    await view.get('[data-testid="part-edit-name"]').setValue('Long bolt')
    await submit(view)

    const { url, method, body } = sent()
    expect([url, method]).toEqual(['/api/parts/7', 'PUT'])
    expect(body.get('articleNumber')).toBe(' 35A ')
    expect(body.get('name')).toBe('Long bolt')
    expect(body.get('photo')).toBeNull()
    expect(body.get('removePhoto')).toBeNull()
    expect(view.emitted('saved')).toHaveLength(1)
  })

  it('removes the photo, and keep brings it back', async () => {
    serve([json({ ...withPhoto, photo: null })])
    const view = mountForm(withPhoto)

    await view.get('[data-testid="part-edit-photo-remove"]').trigger('click')
    expect(has(view, 'part-edit-current-photo')).toBe(false)
    expect(has(view, 'part-edit-no-photo')).toBe(true)
    expect(has(view, 'part-edit-photo-remove')).toBe(false)

    await view.get('[data-testid="part-edit-photo-keep"]').trigger('click')
    expect(has(view, 'part-edit-current-photo')).toBe(true)
    expect(has(view, 'part-edit-no-photo')).toBe(false)
    expect(has(view, 'part-edit-photo-keep')).toBe(false)

    await view.get('[data-testid="part-edit-photo-remove"]').trigger('click')
    await submit(view)

    expect(sent().body.get('removePhoto')).toBe('true')
    expect(sent().body.get('photo')).toBeNull()
  })

  it('replaces the photo with a chosen file, also after remove, and shows it', async () => {
    serve([json(withPhoto)])
    const view = mountForm(withPhoto)

    await view.get('[data-testid="part-edit-photo-remove"]').trigger('click')
    await chooseFile(view, new File(['png'], 'new.png', { type: 'image/png' }))

    expect(view.get('[data-testid="part-edit-new-photo"]').attributes('src')).toBe('blob:preview-1')
    expect(has(view, 'part-edit-current-photo')).toBe(false)
    expect(has(view, 'part-edit-no-photo')).toBe(false)
    expect(has(view, 'part-edit-photo-remove')).toBe(true)
    expect(has(view, 'part-edit-photo-keep')).toBe(true)

    await submit(view)
    expect((sent().body.get('photo') as File).name).toBe('new.png')
    expect(sent().body.get('removePhoto')).toBeNull()
  })

  it('remove drops a new file for a part without a photo, back to no photo', async () => {
    const view = mountForm(withoutPhoto)

    await chooseFile(view, new File(['png'], 'new.png', { type: 'image/png' }))
    expect(has(view, 'part-edit-new-photo')).toBe(true)
    expect(has(view, 'part-edit-no-photo')).toBe(false)
    expect(has(view, 'part-edit-photo-keep')).toBe(false)

    await view.get('[data-testid="part-edit-photo-remove"]').trigger('click')
    expect(has(view, 'part-edit-new-photo')).toBe(false)
    expect(has(view, 'part-edit-no-photo')).toBe(true)
    expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:preview-1')
  })

  it('keeps typed fields and a new photo after a refusal, and a second save sends them again', async () => {
    serve([
      json(
        {
          errors: [
            {
              code: 'articleNumberTaken',
              message: 'Article number "36" is already in the catalogue: Nut.',
              existingPart: { articleNumber: '36', name: 'Nut' },
            },
            nameRequired,
          ],
        },
        409,
      ),
      json(withPhoto),
    ])
    const view = mountForm(withPhoto)

    await view.get('[data-testid="part-edit-article-number"]').setValue('36')
    await view.get('[data-testid="part-edit-name"]').setValue(' ')
    await chooseFile(view, new File(['png'], 'new.png', { type: 'image/png' }))
    await submit(view)

    const errors = view.findAll('[data-testid="part-edit-error"]')
    expect(errors.map((e) => e.attributes('data-code'))).toEqual([
      'articleNumberTaken',
      'nameRequired',
    ])
    expect(errors[0]!.text()).toBe('Article number "36" is already in the catalogue: Nut.')
    expect(value(view, 'part-edit-article-number')).toBe('36')
    expect(value(view, 'part-edit-name')).toBe(' ')
    expect(has(view, 'part-edit-new-photo')).toBe(true)

    await view.get('[data-testid="part-edit-article-number"]').setValue('37')
    await submit(view)

    expect(sent(1).body.get('articleNumber')).toBe('37')
    expect((sent(1).body.get('photo') as File).name).toBe('new.png')
  })

  it('keeps the remove choice after a refusal', async () => {
    serve([json({ errors: [nameRequired] }, 400), json(withPhoto)])
    const view = mountForm(withPhoto)

    await view.get('[data-testid="part-edit-photo-remove"]').trigger('click')
    await submit(view)

    expect(has(view, 'part-edit-no-photo')).toBe(true)
    await submit(view)
    expect(sent(1).body.get('removePhoto')).toBe('true')
  })

  it('drops the new photo after a photoType refusal and returns to keep', async () => {
    serve([json({ errors: [photoType] }, 400), json(withPhoto)])
    const view = mountForm(withPhoto)

    await chooseFile(view, new File(['gif'], 'gear.gif', { type: 'image/gif' }))
    await submit(view)

    expect(view.get('[data-testid="part-edit-error"]').attributes('data-code')).toBe('photoType')
    expect(has(view, 'part-edit-new-photo')).toBe(false)
    expect(has(view, 'part-edit-current-photo')).toBe(true)
    expect(has(view, 'part-edit-photo-keep')).toBe(false)

    await submit(view)
    expect(sent(1).body.get('photo')).toBeNull()
    expect(sent(1).body.get('removePhoto')).toBeNull()
  })

  it('removes the errors as soon as the form is sent again', async () => {
    let answerSecond: (r: Response) => void = () => {}
    const second = new Promise<Response>((resolve) => (answerSecond = resolve))
    fetchMock = vi.fn<(...args: FetchArgs) => Promise<Response>>()
    fetchMock.mockResolvedValueOnce(json({ errors: [nameRequired] }, 400))
    fetchMock.mockReturnValueOnce(second)
    vi.stubGlobal('fetch', fetchMock)
    const view = mountForm(withPhoto)

    await submit(view)
    expect(view.findAll('[data-testid="part-edit-error"]')).toHaveLength(1)

    await submit(view)
    expect(view.findAll('[data-testid="part-edit-error"]')).toHaveLength(0)
    answerSecond(json(withPhoto))
    await flushPromises()
    expect(view.emitted('saved')).toHaveLength(1)
  })

  it('shows one unexpected error on any other failure and stays as it is', async () => {
    serve([new Response('oops', { status: 500 })])
    const view = mountForm(withPhoto)

    await view.get('[data-testid="part-edit-name"]').setValue('Typed')
    await submit(view)

    const errors = view.findAll('[data-testid="part-edit-error"]')
    expect(errors.map((e) => e.attributes('data-code'))).toEqual(['unexpected'])
    expect(value(view, 'part-edit-name')).toBe('Typed')
    expect(view.emitted('saved')).toBeUndefined()
  })

  it('reports gone without an error message', async () => {
    serve([json({ errors: [{ code: 'partGone', message: 'This part no longer exists.' }] }, 404)])
    const view = mountForm(withPhoto)

    await view.get('[data-testid="part-edit-name"]').setValue('')
    await submit(view)

    expect(view.emitted('gone')).toHaveLength(1)
    expect(view.findAll('[data-testid="part-edit-error"]')).toHaveLength(0)
  })

  it('cancel sends nothing', async () => {
    serve([])
    const view = mountForm(withPhoto)

    await view.get('[data-testid="part-edit-name"]').setValue('Changed')
    await view.get('[data-testid="part-edit-cancel"]').trigger('click')

    expect(view.emitted('cancelled')).toHaveLength(1)
    expect(fetchMock).not.toHaveBeenCalled()
  })
})
