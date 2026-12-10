<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { listParts, type Part } from '@/api/parts'
import { formatNumber, listPlaces, type Place } from '@/api/places'
import { addToCount, sortPlaceId, type CountError } from '@/api/counts'

const places = ref<Place[]>([])
const parts = ref<Part[]>([])
const loaded = ref(false)
const loadFailed = ref(false)

// Everything but the picked place starts empty each time the page is opened.
const find = ref('')
const picked = ref<Part | null>(null)
const countText = ref('')
const errors = ref<CountError[]>([])
const added = ref<string | null>(null)
const saving = ref(false)

/** The select's value: '' when no place is picked. */
const placeChoice = computed({
  get: () => (sortPlaceId.value === null ? '' : String(sortPlaceId.value)),
  set: (value: string) => {
    sortPlaceId.value = value === '' ? null : Number(value)
  },
})

const findText = computed(() => find.value.trim().toLowerCase())

const matches = computed(() => {
  const text = findText.value
  if (text === '' || picked.value) return []
  return parts.value.filter(
    (p) => p.articleNumber.toLowerCase().includes(text) || p.name.toLowerCase().includes(text),
  )
})

const noMatch = computed(() => findText.value !== '' && !picked.value && matches.value.length === 0)

/** Forgets the picked place when it is no longer listed. */
function dropUnlistedPlace() {
  if (sortPlaceId.value !== null && !places.value.some((p) => p.id === sortPlaceId.value)) {
    sortPlaceId.value = null
  }
}

async function loadPlaces() {
  places.value = await listPlaces()
  dropUnlistedPlace()
}

async function loadParts() {
  parts.value = await listParts()
}

async function loadAll() {
  try {
    await Promise.all([loadPlaces(), loadParts()])
    loadFailed.value = false
  } catch {
    loadFailed.value = true
  } finally {
    loaded.value = true
  }
}

function findTyped() {
  picked.value = null
}

function pick(part: Part) {
  picked.value = part
}

async function add() {
  errors.value = []
  added.value = null
  saving.value = true
  try {
    const result = await addToCount(sortPlaceId.value, picked.value?.id ?? null, countText.value)
    if (result.kind === 'saved') {
      const { articleNumber, placeName, count } = result.added
      added.value = `${articleNumber} in ${placeName}: now ${formatNumber(count)}`
      find.value = ''
      picked.value = null
      countText.value = ''
    } else if (result.kind === 'refused') {
      errors.value = result.errors
    } else if (result.kind === 'gone') {
      const goneErrors = result.errors.filter((e) => e.code === 'placeGone' || e.code === 'partGone')
      errors.value = goneErrors
      const codes = goneErrors.map((e) => e.code)
      if (codes.includes('partGone')) {
        picked.value = null
        countText.value = ''
      }
      if (codes.includes('placeGone')) sortPlaceId.value = null
      try {
        await Promise.all([loadPlaces(), loadParts()])
        const stillPicked = picked.value
        if (stillPicked && !parts.value.some((p) => p.id === stillPicked.id)) {
          picked.value = null
          countText.value = ''
        }
      } catch {
        loadFailed.value = true
      }
    } else {
      errors.value = [
        {
          code: 'unexpected',
          message: 'Something went wrong; nothing was added. Please try again.',
        },
      ]
    }
  } finally {
    saving.value = false
  }
}

onMounted(loadAll)
</script>

<template>
  <section aria-labelledby="sort-heading">
    <h2 id="sort-heading">Add to counts</h2>
    <p v-if="loadFailed" role="alert">
      The places or parts could not be loaded. Please reload the page.
    </p>
    <template v-else-if="loaded">
      <p v-if="places.length === 0" data-testid="sort-no-places">
        There are no places yet. <RouterLink to="/places">Add a place</RouterLink> first, then come
        back here to add parts to it.
      </p>
      <form v-else data-testid="sort-form" class="form" @submit.prevent="add">
        <div class="field">
          <label for="sort-place">Place</label>
          <select id="sort-place" v-model="placeChoice" data-testid="sort-place">
            <option value="">Pick a place</option>
            <option v-for="place in places" :key="place.id" :value="String(place.id)">
              {{ place.name }}
            </option>
          </select>
        </div>

        <div class="field">
          <label for="sort-find">Find a part</label>
          <input
            id="sort-find"
            v-model="find"
            data-testid="sort-find"
            type="text"
            autocomplete="off"
            @input="findTyped"
          />
          <span class="hint">Article number or name</span>
        </div>

        <ul
          v-if="matches.length > 0"
          data-testid="sort-matches"
          class="matches"
          aria-label="Matching parts"
        >
          <li v-for="part in matches" :key="part.id">
            <button data-testid="sort-match" type="button" class="match" @click="pick(part)">
              <span data-testid="sort-match-number" class="number">{{ part.articleNumber }}</span>
              <span data-testid="sort-match-name">{{ part.name }}</span>
            </button>
          </li>
        </ul>
        <p v-if="noMatch" data-testid="sort-no-match" class="hint">No part matches.</p>
        <p v-if="picked" data-testid="sort-picked" class="picked">
          Picked: <span class="number">{{ picked.articleNumber }}</span> {{ picked.name }}
        </p>

        <div class="field">
          <label for="sort-count">How many</label>
          <input
            id="sort-count"
            v-model="countText"
            data-testid="sort-count"
            type="text"
            inputmode="numeric"
            autocomplete="off"
          />
        </div>

        <button data-testid="sort-add" class="main" type="submit" :disabled="saving">
          Add to count
        </button>
        <p role="status" class="status">
          <span v-if="added" data-testid="sort-added">{{ added }}</span>
        </p>
      </form>
    <div role="alert" class="errors">
      <ul v-if="errors.length > 0">
        <li
          v-for="(error, index) in errors"
          :key="`${index}-${error.code}`"
          data-testid="sort-error"
          :data-code="error.code"
        >
          {{ error.message }}
        </li>
      </ul>
    </div>
    </template>
  </section>
</template>

<style scoped>
a {
  color: #2b5d84;
}

.form {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
  max-width: 28rem;
}

.field {
  display: flex;
  flex-direction: column;
  gap: 0.25rem;
}

.field input,
.field select {
  width: 100%;
  box-sizing: border-box;
}

.hint {
  color: #595959;
  margin: 0;
}

.matches {
  list-style: none;
  margin: 0;
  padding: 0;
}

.matches li {
  border-bottom: 1px solid #ccc;
}

.match {
  display: flex;
  flex-wrap: wrap;
  gap: 0.25rem 0.75rem;
  width: 100%;
  padding: 0.25rem 0.75rem;
  text-align: left;
  font: inherit;
  background: none;
  border: none;
  cursor: pointer;
  overflow-wrap: anywhere;
}

.match:hover {
  text-decoration: underline;
}

.number {
  font-weight: bold;
}

.picked {
  margin: 0;
  overflow-wrap: anywhere;
}

.main {
  color: #fff;
  background: #2b5d84;
  padding: 0.4rem 0.9rem;
  border: none;
  border-radius: 4px;
  font: inherit;
  align-self: flex-start;
}

.main:disabled {
  opacity: 0.6;
}

.errors ul {
  margin: 0;
  padding-left: 1.25rem;
  color: #a40000;
  overflow-wrap: anywhere;
}

.status {
  margin: 0;
  overflow-wrap: anywhere;
}
</style>
