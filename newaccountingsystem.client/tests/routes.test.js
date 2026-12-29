import test from 'node:test'
import assert from 'node:assert/strict'
import { authPaths, legacySection, reportIcons, sectionPaths, sessionRedirect } from '../src/routes.js'

test('every section and onboarding screen has a unique absolute URL', () => {
  const paths = Object.values({ ...authPaths, ...sectionPaths })
  assert.equal(new Set(paths).size, paths.length)
  for (const path of paths) assert.match(path, /^\/[a-z0-9/-]*$/)
  for (const name of Object.keys(reportIcons)) assert.ok(sectionPaths[name].startsWith('/reports/'))
})

test('existing bookmarks resolve to their workspace sections', () => {
  for (const name of Object.keys(sectionPaths)) assert.equal(legacySection('#' + name), name)
  for (const name of ['warehouses', 'categories', 'units']) assert.equal(legacySection('#' + name), 'inventorySetup')
  assert.equal(legacySection('#constructor'), null)
})

test('keep a deep link through login, company and settings setup', () => {
  const query = { next: 'BalanceSheet' }
  const login = sessionRedirect({}, { name: 'BalanceSheet', query: {} })
  assert.deepEqual(login, { name: 'login', query })
  const company = sessionRedirect({ userName: 'user', companyRequired: true }, login)
  assert.deepEqual(company, { name: 'company', query })
  const settings = sessionRedirect({ userName: 'user', settingsRequired: true }, company)
  assert.deepEqual(settings, { name: 'preferences', query })
  assert.deepEqual(sessionRedirect({ userName: 'user' }, settings), { name: 'BalanceSheet' })
  assert.deepEqual(sessionRedirect({ setupRequired: true }, login), { name: 'setup', query })
})

test('a login return target must be a workspace section', () => {
  for (const next of ['https://example.org', '//example.org', 'login', 'constructor', ['newSale']]) {
    assert.deepEqual(sessionRedirect({ userName: 'user' }, { name: 'login', query: { next } }), { name: 'home' })
  }
})
