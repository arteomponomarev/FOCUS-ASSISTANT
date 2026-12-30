import { defineConfig } from '@playwright/test'
import config from './playwright.config'

export default defineConfig({
  ...config,
  testIgnore: [],
  testMatch: '**/completion.spec.ts',
  outputDir: 'test-results/completion',
  reporter: [['list'], ['json', { outputFile: 'test-results/completion-results.json' }]],
})
