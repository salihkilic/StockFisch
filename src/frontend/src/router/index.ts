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
    {
      path: '/places',
      name: 'places',
      component: () => import('../views/PlacesView.vue'),
    },
    {
      path: '/sort',
      name: 'sort',
      component: () => import('../views/SortView.vue'),
    },
    {
      path: '/parts/:id(\\d+)',
      name: 'part',
      component: () => import('../views/PartView.vue'),
    },
  ],
})

export default router
