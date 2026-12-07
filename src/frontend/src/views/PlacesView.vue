<script setup lang="ts">
import { nextTick, onMounted, ref } from 'vue'
import {
  addPlace,
  formatNumber,
  listPlaces,
  notEmptyMessage,
  removePlace,
  renamePlace,
  type Place,
  type PlaceError,
} from '@/api/places'

const name = ref('')
const errors = ref<PlaceError[]>([])
const saving = ref(false)

const places = ref<Place[]>([])
const loaded = ref(false)
const loadFailed = ref(false)

/** At most one rename form or remove question is open at a time, never both. */
type Panel = { kind: 'none' } | { kind: 'edit'; place: Place } | { kind: 'remove'; place: Place }
const panel = ref<Panel>({ kind: 'none' })

/** Page messages, removed by the next click on save, rename or remove. */
const refusedMessage = ref<string | null>(null)
const placeGone = ref(false)

const editName = ref('')
const editErrors = ref<PlaceError[]>([])
const editSaving = ref(false)
const editInput = ref<HTMLInputElement[]>([])

const removing = ref(false)
const removeFailed = ref(false)
const removeCancel = ref<HTMLButtonElement[]>([])

const unexpected = (what: string): PlaceError => ({
  code: 'unexpected',
  message: `Something went wrong; the place was not ${what}. Please try again.`,
})

async function loadPlaces() {
  try {
    places.value = await listPlaces()
    loadFailed.value = false
  } catch {
    loadFailed.value = true
  } finally {
    loaded.value = true
  }
}

function clearMessages() {
  refusedMessage.value = null
  placeGone.value = false
}

function closePanel() {
  panel.value = { kind: 'none' }
}

async function save() {
  errors.value = []
  clearMessages()
  saving.value = true
  try {
    const result = await addPlace(name.value)
    if (result.kind === 'saved') {
      name.value = ''
      await loadPlaces()
    } else if (result.kind === 'refused') {
      errors.value = result.errors
    } else {
      errors.value = [unexpected('saved')]
    }
  } finally {
    saving.value = false
  }
}

async function openRename(place: Place) {
  clearMessages()
  editName.value = place.name
  editErrors.value = []
  panel.value = { kind: 'edit', place }
  await nextTick()
  editInput.value[0]?.focus()
}

async function saveRename(place: Place) {
  editErrors.value = []
  editSaving.value = true
  try {
    const result = await renamePlace(place.id, editName.value)
    if (result.kind === 'saved') {
      closePanel()
      await loadPlaces()
    } else if (result.kind === 'gone') {
      closePanel()
      placeGone.value = true
      await loadPlaces()
    } else if (result.kind === 'refused') {
      editErrors.value = result.errors
    } else {
      editErrors.value = [unexpected('renamed')]
    }
  } finally {
    editSaving.value = false
  }
}

async function askRemove(place: Place) {
  clearMessages()
  closePanel()
  removeFailed.value = false
  await loadPlaces()
  if (loadFailed.value) return
  const current = places.value.find((p) => p.id === place.id)
  if (!current) {
    placeGone.value = true
  } else if (current.pieces > 0) {
    refusedMessage.value = notEmptyMessage(current.name, current.pieces)
  } else {
    panel.value = { kind: 'remove', place: current }
    await nextTick()
    removeCancel.value[0]?.focus()
  }
}

async function confirmRemove(place: Place) {
  removeFailed.value = false
  removing.value = true
  try {
    const result = await removePlace(place.id)
    if (result.kind === 'failed') {
      removeFailed.value = true
      return
    }
    closePanel()
    if (result.kind === 'gone') placeGone.value = true
    if (result.kind === 'refused') {
      refusedMessage.value = result.errors[0]?.message ?? notEmptyMessage(place.name, place.pieces)
    }
    await loadPlaces()
  } finally {
    removing.value = false
  }
}

onMounted(loadPlaces)
</script>

<template>
  <section aria-labelledby="add-place-heading">
    <h2 id="add-place-heading">Add a place</h2>
    <form data-testid="place-form" class="form" @submit.prevent="save">
      <div class="field">
        <label for="place-name">Name</label>
        <input
          id="place-name"
          v-model="name"
          data-testid="place-name"
          type="text"
          autocomplete="off"
        />
      </div>
      <div role="alert" class="errors">
        <ul v-if="errors.length > 0">
          <li
            v-for="(error, index) in errors"
            :key="`${index}-${error.code}`"
            data-testid="place-form-error"
            :data-code="error.code"
          >
            {{ error.message }}
          </li>
        </ul>
      </div>
      <button data-testid="place-save" class="main" type="submit" :disabled="saving">
        Save place
      </button>
    </form>
  </section>

  <section aria-labelledby="places-heading">
    <h2 id="places-heading">Places</h2>
    <p v-if="refusedMessage" data-testid="place-remove-refused" role="alert" class="message">
      {{ refusedMessage }}
    </p>
    <p v-if="placeGone" data-testid="place-gone" role="alert" class="message">
      This place no longer exists. It may have been removed elsewhere; the list now shows the
      current places.
    </p>
    <p v-if="loadFailed" role="alert">The places could not be loaded. Please reload the page.</p>
    <ul data-testid="places-list" class="places-list" aria-labelledby="places-heading">
      <li v-for="place in places" :key="place.id" data-testid="place-row" class="place-row">
        <div class="place-line">
          <span data-testid="place-row-name" class="place-name">{{ place.name }}</span>
          <span class="pieces">{{ formatNumber(place.pieces) }} pieces</span>
          <span class="actions">
            <button
              data-testid="place-row-rename"
              type="button"
              :aria-label="`Rename ${place.name}`"
              @click="openRename(place)"
            >
              Rename
            </button>
            <button
              data-testid="place-row-remove"
              type="button"
              :aria-label="`Remove ${place.name}`"
              @click="askRemove(place)"
            >
              Remove
            </button>
          </span>
        </div>

        <form
          v-if="panel.kind === 'edit' && panel.place.id === place.id"
          data-testid="place-edit-form"
          class="form panel"
          @submit.prevent="saveRename(place)"
        >
          <div class="field">
            <label :for="`place-edit-name-${place.id}`">New name</label>
            <input
              :id="`place-edit-name-${place.id}`"
              ref="editInput"
              v-model="editName"
              data-testid="place-edit-name"
              type="text"
              autocomplete="off"
            />
          </div>
          <div role="alert" class="errors">
            <ul v-if="editErrors.length > 0">
              <li
                v-for="(error, index) in editErrors"
                :key="`${index}-${error.code}`"
                data-testid="place-edit-error"
                :data-code="error.code"
              >
                {{ error.message }}
              </li>
            </ul>
          </div>
          <div class="buttons">
            <button
              data-testid="place-edit-save"
              class="main"
              type="submit"
              :disabled="editSaving"
            >
              Save place
            </button>
            <button data-testid="place-edit-cancel" type="button" @click="closePanel">
              Cancel
            </button>
          </div>
        </form>

        <div
          v-if="panel.kind === 'remove' && panel.place.id === place.id"
          data-testid="place-remove-confirm"
          class="form panel"
        >
          <p data-testid="place-remove-question" class="question">
            Remove {{ panel.place.name }}? This can't be undone.
          </p>
          <div role="alert" class="errors">
            <ul v-if="removeFailed">
              <li>Something went wrong; the place was not removed. Please try again.</li>
            </ul>
          </div>
          <div class="buttons">
            <button
              data-testid="place-remove-yes"
              class="main"
              type="button"
              :disabled="removing"
              @click="confirmRemove(panel.place)"
            >
              Remove place
            </button>
            <button
              ref="removeCancel"
              data-testid="place-remove-cancel"
              type="button"
              @click="closePanel"
            >
              Cancel
            </button>
          </div>
        </div>
      </li>
    </ul>
    <p v-if="loaded && !loadFailed && places.length === 0" data-testid="places-empty">
      No places yet.
    </p>
  </section>
</template>

<style scoped>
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

.field input {
  width: 100%;
  box-sizing: border-box;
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

.buttons {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  align-items: center;
}

.errors ul {
  margin: 0;
  padding-left: 1.25rem;
  color: #a40000;
}

.message {
  color: #a40000;
  overflow-wrap: anywhere;
}

.places-list {
  list-style: none;
  margin: 0.5rem 0 0;
  padding: 0;
}

.place-row {
  padding: 0.25rem 0.75rem;
  border-bottom: 1px solid #ccc;
}

.place-line {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.25rem 0.75rem;
}

.place-name {
  overflow-wrap: anywhere;
  min-width: 0;
}

.pieces {
  color: #595959;
}

.actions {
  display: flex;
  gap: 0.5rem;
  margin-left: auto;
}

.panel {
  margin: 0.5rem 0;
}

.question {
  margin: 0;
  overflow-wrap: anywhere;
}
</style>
