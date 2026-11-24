import { defineConfig, mergeConfig } from 'vitest/config'
import viteConfig from './vite.config'

// Reutiliza la configuración de Vite (alias @, plugin React) y añade la de pruebas
export default mergeConfig(
  viteConfig,
  defineConfig({
    test: {
      environment: 'jsdom',
      setupFiles: ['./src/test/setup.ts'],
      // Vitest vacía los .css en pruebas; lightThemeCoverage.test.ts necesita el texto de index.css (?raw)
      css: { include: [/index\.css\?raw$/] },
      coverage: {
        reporter: ['text', 'html'],
        include: ['src/**/*.{ts,tsx}'],
      },
    },
  }),
)
