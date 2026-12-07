<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import {
  photoDisplaySize,
  thumbnailUrl,
  updatePart,
  type Part,
  type PartError,
  type PhotoChoice,
} from '@/api/parts'

const props = defineProps<{ part: Part }>()
const emit = defineEmits<{ saved: []; cancelled: []; gone: [] }>()

const articleNumber = ref(props.part.articleNumber)
const name = ref(props.part.name)
const choice = ref<PhotoChoice>({ kind: 'keep' })
const newPhotoUrl = ref<string | null>(null)
const errors = ref<PartError[]>([])
const saving = ref(false)

const articleNumberInput = ref<HTMLInputElement | null>(null)
const photoInput = ref<HTMLInputElement | null>(null)

const photoErrorCodes = ['photoType', 'photoTooLarge']

const hasSavedPhoto = computed(() => props.part.photo !== null)
/** Whether saving now would leave the part with a photo. */
const keepsAPhoto = computed(
  () => choice.value.kind === 'replace' || (choice.value.kind === 'keep' && hasSavedPhoto.value),
)
const currentPhotoSize = computed(() =>
  props.part.photo ? photoDisplaySize(props.part.photo) : null,
)

function setPreview(file: File | null) {
  if (newPhotoUrl.value) URL.revokeObjectURL(newPhotoUrl.value)
  newPhotoUrl.value = file ? URL.createObjectURL(file) : null
}

/** Forgets a newly chosen file, in the form and in the file input. */
function dropNewPhoto() {
  setPreview(null)
  if (photoInput.value) photoInput.value.value = ''
}

function photoChosen() {
  const file = photoInput.value?.files?.[0]
  // Closing the file picker without a choice leaves the choice as it was.
  if (!file) return
  choice.value = { kind: 'replace', file }
  setPreview(file)
}

function removePhoto() {
  dropNewPhoto()
  choice.value = hasSavedPhoto.value ? { kind: 'remove' } : { kind: 'keep' }
}

function keepPhoto() {
  dropNewPhoto()
  choice.value = { kind: 'keep' }
}

async function save() {
  errors.value = []
  saving.value = true
  try {
    const result = await updatePart(props.part.id, articleNumber.value, name.value, choice.value)
    if (result.kind === 'saved') {
      emit('saved')
    } else if (result.kind === 'gone') {
      emit('gone')
    } else if (result.kind === 'refused') {
      errors.value = result.errors
      // Only a photo that is itself refused is dropped; everything else stays as typed and chosen.
      if (result.errors.some((e) => photoErrorCodes.includes(e.code))) keepPhoto()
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

onMounted(() => articleNumberInput.value?.focus())
onBeforeUnmount(() => setPreview(null))
</script>

<template>
  <section aria-labelledby="edit-part-heading">
    <h2 id="edit-part-heading">Edit {{ part.articleNumber }} {{ part.name }}</h2>
    <form data-testid="part-edit-form" class="part-form" @submit.prevent="save">
      <div class="field">
        <label for="part-edit-article-number">Article number</label>
        <input
          id="part-edit-article-number"
          ref="articleNumberInput"
          v-model="articleNumber"
          data-testid="part-edit-article-number"
          type="text"
          autocomplete="off"
        />
      </div>
      <div class="field">
        <label for="part-edit-name">Name</label>
        <input
          id="part-edit-name"
          v-model="name"
          data-testid="part-edit-name"
          type="text"
          autocomplete="off"
        />
      </div>
      <fieldset class="photo">
        <legend>Photo</legend>
        <img
          v-if="choice.kind === 'keep' && part.photo"
          data-testid="part-edit-current-photo"
          :src="thumbnailUrl(part)"
          :width="currentPhotoSize!.width"
          :height="currentPhotoSize!.height"
          :alt="`Current photo of ${part.name}`"
        />
        <img
          v-if="choice.kind === 'replace' && newPhotoUrl"
          data-testid="part-edit-new-photo"
          class="new-photo"
          :src="newPhotoUrl"
          :alt="`New photo for ${part.name}`"
        />
        <p v-if="!keepsAPhoto" data-testid="part-edit-no-photo" class="no-photo">
          {{
            choice.kind === 'remove'
              ? 'No photo: the current photo is removed when you save.'
              : 'This part has no photo.'
          }}
        </p>
        <div v-if="keepsAPhoto || (hasSavedPhoto && choice.kind !== 'keep')" class="photo-actions">
          <button
            v-if="keepsAPhoto"
            data-testid="part-edit-photo-remove"
            type="button"
            @click="removePhoto"
          >
            Remove photo
          </button>
          <button
            v-if="hasSavedPhoto && choice.kind !== 'keep'"
            data-testid="part-edit-photo-keep"
            type="button"
            @click="keepPhoto"
          >
            Keep current photo
          </button>
        </div>
        <div class="field">
          <label for="part-edit-photo">New photo (optional)</label>
          <input
            id="part-edit-photo"
            ref="photoInput"
            data-testid="part-edit-photo"
            type="file"
            accept="image/jpeg,image/png,image/webp"
            @change="photoChosen"
          />
        </div>
      </fieldset>
      <div role="alert" class="errors">
        <ul v-if="errors.length > 0">
          <li
            v-for="(error, index) in errors"
            :key="`${index}-${error.code}`"
            data-testid="part-edit-error"
            :data-code="error.code"
          >
            {{ error.message }}
          </li>
        </ul>
      </div>
      <div class="buttons">
        <button data-testid="part-edit-save" class="main" type="submit" :disabled="saving">
          Save part
        </button>
        <button data-testid="part-edit-cancel" type="button" @click="emit('cancelled')">
          Cancel
        </button>
      </div>
    </form>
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

.photo {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 0.5rem;
  margin: 0;
  padding: 0;
  border: none;
}

.photo legend {
  padding: 0;
  margin-bottom: 0.25rem;
}

.photo .field {
  align-self: stretch;
}

.new-photo {
  max-width: 64px;
  max-height: 64px;
}

.no-photo {
  margin: 0;
  color: #595959;
}

.photo-actions,
.buttons {
  display: flex;
  gap: 0.5rem;
  align-items: center;
}

.errors ul {
  margin: 0;
  padding-left: 1.25rem;
  color: #a40000;
}

.main {
  color: #fff;
  background: #2b5d84;
  padding: 0.4rem 0.9rem;
  border: none;
  border-radius: 4px;
  font: inherit;
}

.main:disabled {
  opacity: 0.6;
}
</style>
