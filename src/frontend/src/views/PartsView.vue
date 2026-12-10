<script setup lang="ts">
import { nextTick, onMounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { formatNumber } from '@/api/places'
import PartEditForm from '@/components/PartEditForm.vue'
import {
  addPart,
  deletePart,
  listParts,
  photoDisplaySize,
  thumbnailUrl,
  type Part,
  type PartError,
} from '@/api/parts'

const articleNumber = ref('')
const name = ref('')
const photoInput = ref<HTMLInputElement | null>(null)
const errors = ref<PartError[]>([])
const saving = ref(false)

const parts = ref<Part[]>([])
const loaded = ref(false)
const loadFailed = ref(false)

const photoErrorCodes = ['photoType', 'photoTooLarge']

/** At most one edit form or delete question is open at a time, never both. */
type Panel =
  | { kind: 'none' }
  | { kind: 'edit'; part: Part; opening: number }
  | { kind: 'delete'; part: Part; opening: number }
const panel = ref<Panel>({ kind: 'none' })
/** Counts openings, so that opening a form again starts it afresh. */
let openings = 0
/** Shown after an edit or delete found the part gone; removed only by the next edit, delete or add. */
const partGone = ref(false)

function openEdit(part: Part) {
  partGone.value = false
  panel.value = { kind: 'edit', part, opening: ++openings }
}

const deleting = ref(false)
const deleteFailed = ref(false)
const deleteCancel = ref<HTMLButtonElement | null>(null)

async function askDelete(part: Part) {
  partGone.value = false
  deleteFailed.value = false
  panel.value = { kind: 'delete', part, opening: ++openings }
  await nextTick()
  deleteCancel.value?.focus()
}

async function confirmDelete(part: Part) {
  deleteFailed.value = false
  deleting.value = true
  try {
    const result = await deletePart(part.id)
    if (result.kind === 'failed') {
      deleteFailed.value = true
      return
    }
    closePanel()
    if (result.kind === 'gone') partGone.value = true
    await loadParts()
  } finally {
    deleting.value = false
  }
}

function closePanel() {
  panel.value = { kind: 'none' }
}

async function edited() {
  closePanel()
  await loadParts()
}

async function editFoundPartGone() {
  closePanel()
  partGone.value = true
  await loadParts()
}

async function loadParts() {
  try {
    parts.value = await listParts()
    loadFailed.value = false
  } catch {
    loadFailed.value = true
  } finally {
    loaded.value = true
  }
}

async function save() {
  errors.value = []
  partGone.value = false
  saving.value = true
  try {
    const photo = photoInput.value?.files?.[0] ?? null
    const result = await addPart(articleNumber.value, name.value, photo)
    if (result.kind === 'saved') {
      articleNumber.value = ''
      name.value = ''
      if (photoInput.value) photoInput.value.value = ''
      await loadParts()
    } else if (result.kind === 'refused') {
      errors.value = result.errors
      // Only a photo that is itself refused is cleared; everything else stays as typed and chosen.
      if (result.errors.some((e) => photoErrorCodes.includes(e.code)) && photoInput.value) {
        photoInput.value.value = ''
      }
    } else {
      errors.value = [
        {
          code: 'unexpected',
          message: 'Something went wrong; the part was not saved. Please try again.',
        },
      ]
    }
  } finally {
    saving.value = false
  }
}

onMounted(loadParts)
</script>

<template>
  <section aria-labelledby="add-part-heading">
    <h2 id="add-part-heading">Add a part</h2>
    <form data-testid="part-form" class="part-form" @submit.prevent="save">
      <div class="field">
        <label for="part-article-number">Article number</label>
        <input
          id="part-article-number"
          v-model="articleNumber"
          data-testid="part-article-number"
          type="text"
          autocomplete="off"
        />
      </div>
      <div class="field">
        <label for="part-name">Name</label>
        <input
          id="part-name"
          v-model="name"
          data-testid="part-name"
          type="text"
          autocomplete="off"
        />
      </div>
      <div class="field">
        <label for="part-photo">Photo (optional)</label>
        <input
          id="part-photo"
          ref="photoInput"
          data-testid="part-photo"
          type="file"
          accept="image/jpeg,image/png,image/webp"
        />
      </div>
      <div role="alert" class="errors">
        <ul v-if="errors.length > 0">
          <li
            v-for="(error, index) in errors"
            :key="`${index}-${error.code}`"
            data-testid="part-form-error"
            :data-code="error.code"
          >
            {{ error.message }}
          </li>
        </ul>
      </div>
      <button data-testid="part-save" class="main" type="submit" :disabled="saving">
        Save part
      </button>
    </form>
  </section>

  <PartEditForm
    v-if="panel.kind === 'edit'"
    :key="panel.opening"
    :part="panel.part"
    @saved="edited"
    @cancelled="closePanel"
    @gone="editFoundPartGone"
  />

  <section
    v-if="panel.kind === 'delete'"
    :key="panel.opening"
    data-testid="part-delete-confirm"
    aria-labelledby="delete-part-heading"
    class="delete-confirm"
  >
    <h2 id="delete-part-heading">Delete a part</h2>
    <p data-testid="part-delete-question">
      Delete {{ panel.part.articleNumber }} {{ panel.part.name }}? The part and its photo are
      deleted for good; this can't be undone.
    </p>
    <div role="alert" class="errors">
      <ul v-if="deleteFailed">
        <li data-testid="part-delete-error">
          Something went wrong; the part was not deleted. Please try again.
        </li>
      </ul>
    </div>
    <div class="buttons">
      <button
        data-testid="part-delete-confirm-yes"
        class="main"
        type="button"
        :disabled="deleting"
        @click="confirmDelete(panel.part)"
      >
        Delete part
      </button>
      <button ref="deleteCancel" data-testid="part-delete-cancel" type="button" @click="closePanel">
        Cancel
      </button>
    </div>
  </section>

  <section aria-labelledby="parts-heading">
    <h2 id="parts-heading">Parts</h2>
    <p v-if="partGone" data-testid="part-gone" role="alert" class="part-gone">
      This part no longer exists. It may have been deleted elsewhere; the list now shows the current
      parts.
    </p>
    <table data-testid="parts-list" class="parts-list">
      <thead>
        <tr>
          <th scope="col">Photo</th>
          <th scope="col">Article number</th>
          <th scope="col">Name</th>
          <th scope="col">Total</th>
          <th scope="col">Actions</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="part in parts" :key="part.id" data-testid="part-row">
          <td class="photo">
            <img
              v-if="part.photo"
              data-testid="part-row-photo"
              :src="thumbnailUrl(part)"
              :width="photoDisplaySize(part.photo).width"
              :height="photoDisplaySize(part.photo).height"
              :alt="`Photo of ${part.name}`"
            />
          </td>
          <td data-testid="part-row-number">
            <RouterLink data-testid="part-row-open" :to="`/parts/${part.id}`">{{
              part.articleNumber
            }}</RouterLink>
          </td>
          <td data-testid="part-row-name">{{ part.name }}</td>
          <td data-testid="part-row-total">{{ formatNumber(part.total) }}</td>
          <td class="actions">
            <button
              data-testid="part-row-edit"
              type="button"
              :aria-label="`Edit ${part.articleNumber} ${part.name}`"
              @click="openEdit(part)"
            >
              Edit
            </button>
            <button
              data-testid="part-row-delete"
              type="button"
              :aria-label="`Delete ${part.articleNumber} ${part.name}`"
              @click="askDelete(part)"
            >
              Delete
            </button>
          </td>
        </tr>
      </tbody>
    </table>
    <p v-if="loaded && !loadFailed && parts.length === 0" data-testid="parts-empty">
      No parts yet.
    </p>
    <p v-if="loadFailed" role="alert">The parts could not be loaded. Please reload the page.</p>
  </section>
</template>

<style scoped>
.part-form {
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

.delete-confirm {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
  max-width: 28rem;
}

.delete-confirm h2 {
  margin-bottom: 0;
}

.delete-confirm p {
  margin: 0;
}

.buttons {
  display: flex;
  gap: 0.5rem;
  align-items: center;
}

.part-gone {
  color: #a40000;
}

.parts-list td.actions {
  white-space: nowrap;
}

.parts-list td.actions button + button {
  margin-left: 0.5rem;
}

.errors ul {
  margin: 0;
  padding-left: 1.25rem;
  color: #a40000;
}

.parts-list {
  border-collapse: collapse;
  margin-top: 0.5rem;
}

.parts-list th,
.parts-list td {
  text-align: left;
  padding: 0.25rem 0.75rem;
  border-bottom: 1px solid #ccc;
  vertical-align: middle;
}

.parts-list a {
  color: #2b5d84;
}

.parts-list td.photo {
  width: 64px;
  height: 64px;
}
</style>
