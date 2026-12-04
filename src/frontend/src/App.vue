<script setup lang="ts">
import { RouterView } from 'vue-router'
</script>

<template>
  <header>
    <h1>StockFisch</h1>
  </header>
  <main>
    <RouterView />
  </main>
  <footer class="app-footer" data-testid="app-footer">StockFisch: your fischertechnik parts</footer>
</template>
