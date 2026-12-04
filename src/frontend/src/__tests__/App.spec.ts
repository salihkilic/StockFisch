import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createMemoryHistory, createRouter } from 'vue-router'
import App from '../App.vue'
import appRouter from '../router'
import type { Part } from '@/api/parts'

const FOOTER_TEXT = 'StockFisch: your fischertechnik parts'

let wrapper: VueWrapper | undefined

function serve(parts: Part[]) {
  vi.stubGlobal(
    'fetch',
    vi.fn(
      async () =>
        new Response(JSON.stringify(parts), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        }),
    ),
  )
}

async function mountAt(path: string) {
  const router = createRouter({ history: createMemoryHistory(), routes: appRouter.options.routes })
  await router.push(path)
  await router.isReady()
  wrapper = mount(App, { global: { plugins: [router] }, attachTo: document.body })
  await flushPromises()
  return wrapper
}

afterEach(() => {
  wrapper?.unmount()
  wrapper = undefined
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

describe('App footer', () => {
  it('shows the footer on the empty catalogue', async () => {
    serve([])
    const app = await mountAt('/')
    expect(app.get('[data-testid="app-footer"]').text().trim()).toBe(FOOTER_TEXT)
    expect(app.find('[data-testid="parts-empty"]').exists()).toBe(true)
  })

  it('shows the footer on a catalogue with parts', async () => {
    serve([{ id: 1, articleNumber: '31001', name: 'Bolt', photo: null }])
    const app = await mountAt('/')
    expect(app.get('[data-testid="app-footer"]').text().trim()).toBe(FOOTER_TEXT)
    expect(app.findAll('[data-testid="part-row"]')).toHaveLength(1)
  })

  it('shows the footer on an unknown address', async () => {
    vi.spyOn(console, 'warn').mockImplementation(() => {})
    serve([])
    const app = await mountAt('/no-such-page')
    expect(app.get('[data-testid="app-footer"]').text().trim()).toBe(FOOTER_TEXT)
  })

  it('holds no link or button', async () => {
    serve([])
    const app = await mountAt('/')
    const footer = app.get('[data-testid="app-footer"]')
    expect(footer.findAll('a, button')).toHaveLength(0)
  })

  it('comes after the main element', async () => {
    serve([])
    const app = await mountAt('/')
    const main = app.get('main').element
    const footer = app.get('[data-testid="app-footer"]').element
    expect(footer.tagName).toBe('FOOTER')
    expect(main.compareDocumentPosition(footer) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })
})
