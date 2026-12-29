import { defineNuxtRouteMiddleware, navigateTo } from '#imports'
import { legacySection } from '../../src/routes.js'

export default defineNuxtRouteMiddleware(to => {
  const section = legacySection(to.hash)
  if (section || to.name === 'unknown') {
    return navigateTo({ name: section || 'home' }, { replace: true })
  }
})
