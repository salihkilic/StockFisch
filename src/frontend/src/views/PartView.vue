<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { formatNumber } from '@/api/places'
import { getPart, setCount, type CountError, type PartDetail, type PartPlace } from '@/api/counts'

const route = useRoute()

type State = 'loading' | 'found' | 'missing' | 'failed'
const state = ref<State>('loading')
const part = ref<PartDetail | null>(null)

/** Shown after a correction found the place gone; removed by the next click on part-place-set. */
const placeGone = ref(false)

/** The place whose count form is open; at most one at a time. */
const openPlaceId = ref<number | null>(null)
const newCount = ref('')
const error = ref<CountError | null>(null)
const saving = ref(false)
const countInput = ref<HTMLInputElement[]>([])

async function load(id: number) {
  const result = await getPart(id)
  if (result.kind === 'found') {
    part.value = result.part
    state.value = 'found'
  } else if (result.kind === 'gone') {
    part.value = null
    state.value = 'missing'
  } else {
    part.value = null
    state.value = 'failed'
  }
}

watch(
  () => route.params.id,
  async (id) => {
    closeForm()
    placeGone.value = false
    state.value = 'loading'
    await load(Number(id))
  },
  { immediate: true },
)

function closeForm() {
  openPlaceId.value = null
  newCount.value = ''
  error.value = null
}

async function openForm(place: PartPlace) {
  placeGone.value = false
  error.value = null
  newCount.value = String(place.count)
  openPlaceId.value = place.placeId
  await nextTick()
  countInput.value[0]?.focus()
}

async function save(place: PartPlace) {
  if (!part.value) return
  const partId = part.value.id
  error.value = null
  saving.value = true
  try {
    const result = await setCount(partId, place.placeId, newCount.value)
    if (result.kind === 'saved') {
      closeForm()
      part.value = result.part
    } else if (result.kind === 'refused') {
      error.value = result.errors[0] ?? null
    } else if (result.kind === 'gone') {
      closeForm()
      if (result.errors.some((e) => e.code === 'partGone')) {
        part.value = null
        state.value = 'missing'
      } else {
        placeGone.value = true
        await load(partId)
      }
    } else {
      error.value = {
        code: 'unexpected',
        message: 'Something went wrong; the count was not changed. Please try again.',
      }
    }
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <p v-if="state === 'missing'" data-testid="part-view-missing" role="alert" class="message">
    This part does not exist. It may have been deleted; see the parts list for the current parts.
  </p>
  <p v-else-if="state === 'failed'" role="alert">
    The part could not be loaded. Please reload the page.
  </p>
  <div v-else-if="state === 'found' && part" data-testid="part-view">
    <section aria-labelledby="part-heading">
      <h2 id="part-heading" class="part-heading">
        <span data-testid="part-view-number">{{ part.articleNumber }}</span>
        {{ ' ' }}
        <span data-testid="part-view-name">{{ part.name }}</span>
      </h2>
      <p class="total">
        Total: <span data-testid="part-view-total">{{ formatNumber(part.total) }}</span>
      </p>
    </section>

    <section aria-labelledby="part-places-heading">
      <h2 id="part-places-heading">Places</h2>
      <p v-if="placeGone" data-testid="part-view-message" role="alert" class="message">
        This place no longer exists. It may have been removed elsewhere; the part now shows its
        current places.
      </p>
      <p v-if="part.places.length === 0" data-testid="part-view-no-places">
        This part is in no place yet.
      </p>
      <ul v-else class="places" aria-labelledby="part-places-heading">
        <li
          v-for="place in part.places"
          :key="place.placeId"
          data-testid="part-place-row"
          class="place-row"
        >
          <div class="place-line">
            <span data-testid="part-place-name" class="place-name">{{ place.name }}</span>
            <span data-testid="part-place-count" class="count">{{
              formatNumber(place.count)
            }}</span>
            <button
              data-testid="part-place-set"
              type="button"
              class="set"
              :aria-label="`Set count in ${place.name}`"
              @click="openForm(place)"
            >
              Set count
            </button>
          </div>

          <form
            v-if="openPlaceId === place.placeId"
            data-testid="part-place-form"
            class="form"
            @submit.prevent="save(place)"
          >
            <div class="field">
              <label :for="`part-place-new-count-${place.placeId}`">
                Count in {{ place.name }}
              </label>
              <input
                :id="`part-place-new-count-${place.placeId}`"
                ref="countInput"
                v-model="newCount"
                data-testid="part-place-new-count"
                type="text"
                inputmode="numeric"
                autocomplete="off"
              />
              <span class="hint">0 takes the part out of this place.</span>
            </div>
            <div role="alert" class="errors">
              <ul v-if="error">
                <li data-testid="part-place-error" :data-code="error.code">
                  {{ error.message }}
                </li>
              </ul>
            </div>
            <div class="buttons">
              <button data-testid="part-place-save" class="main" type="submit" :disabled="saving">
                Save count
              </button>
              <button data-testid="part-place-cancel" type="button" @click="closeForm">
                Cancel
              </button>
            </div>
          </form>
        </li>
      </ul>
    </section>
  </div>
</template>

<style scoped>
.part-heading {
  overflow-wrap: anywhere;
}

.total {
  margin: 0;
}

.message {
  color: #a40000;
}

.places {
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

.place-name::after {
  content: ':';
}

.set {
  margin-left: auto;
}

.form {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
  max-width: 28rem;
  margin: 0.5rem 0;
}

.field {
  display: flex;
  flex-direction: column;
  gap: 0.25rem;
}

.field label {
  overflow-wrap: anywhere;
}

.field input {
  width: 100%;
  box-sizing: border-box;
}

.hint {
  color: #595959;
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
  list-style: disc;
}
</style>
