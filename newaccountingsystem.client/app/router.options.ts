import type { RouterConfig } from '@nuxt/schema'
import { authPaths, sectionPaths } from '../src/routes.js'

export default {
  routes(generated) {
    // The dev server may still have an older generated list after a hot update.
    const paths = { ...authPaths, ...sectionPaths }
    const workspace = generated.find(route => route.path === '/')
    if (!workspace) return generated
    return [
      ...Object.entries(paths).map(([name, path]) => ({ ...workspace, name, path })),
      { path: '/account/accounts', redirect: { name: 'accounts' } },
      ...generated.filter(route => !Object.hasOwn(paths, String(route.name))),
    ]
  },
} satisfies RouterConfig
