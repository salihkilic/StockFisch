<script setup lang="ts">
import { RouterLink, RouterView } from 'vue-router'
</script>

<template>
  <header>
    <h1>StockFisch</h1>
    <nav aria-label="Main">
      <RouterLink data-testid="nav-parts" to="/">Parts</RouterLink>
      <RouterLink data-testid="nav-places" to="/places">Places</RouterLink>
      <RouterLink data-testid="nav-sort" to="/sort">Sort</RouterLink>
    </nav>
  </header>
  <main>
    <RouterView />
  </main>
</template>

<style scoped>
nav {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem 1.25rem;
}

nav a {
  color: #2b5d84;
}

nav a.router-link-exact-active {
  font-weight: bold;
}
</style>
