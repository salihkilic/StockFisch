import { createRouter, createWebHistory } from 'vue-router'
import PartsView from '../views/PartsView.vue'

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/',
      name: 'parts',
      component: PartsView,
    },
  ],
})

export default router
