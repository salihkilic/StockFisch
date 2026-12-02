import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import HomeView from '../HomeView.vue'

describe('HomeView', () => {
  it('says there are no parts yet', () => {
    expect(mount(HomeView).text()).toContain('No parts yet.')
  })
})
