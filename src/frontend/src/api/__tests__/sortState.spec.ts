import { beforeEach, describe, expect, it } from 'vitest'
import { loadSortState, resetSortState, sortState } from '../sortState'

beforeEach(() => {
  sessionStorage.clear()
  resetSortState()
})

describe('sortState', () => {
  it('writes every change at once', () => {
    sortState.placeId = 3
    expect(JSON.parse(sessionStorage.getItem('stockfisch.sort')!).placeId).toBe(3)
    sortState.find = 'bo'
    sortState.partId = 7
    sortState.count = '5'
    expect(JSON.parse(sessionStorage.getItem('stockfisch.sort')!)).toEqual({
      placeId: 3,
      find: 'bo',
      partId: 7,
      count: '5',
    })
  })

  it('loads all four fields back', () => {
    sessionStorage.setItem(
      'stockfisch.sort',
      JSON.stringify({ placeId: 2, find: 'x', partId: 9, count: '4' }),
    )
    loadSortState()
    expect({ ...sortState }).toEqual({ placeId: 2, find: 'x', partId: 9, count: '4' })
  })

  it('loads unparsable or wrongly typed data as empty', () => {
    sessionStorage.setItem('stockfisch.sort', '{nope')
    loadSortState()
    expect({ ...sortState }).toEqual({ placeId: null, find: '', partId: null, count: '' })
    sessionStorage.setItem(
      'stockfisch.sort',
      JSON.stringify({ placeId: '2', find: 5, partId: 1.5, count: null }),
    )
    loadSortState()
    expect({ ...sortState }).toEqual({ placeId: null, find: '', partId: null, count: '' })
  })
})
