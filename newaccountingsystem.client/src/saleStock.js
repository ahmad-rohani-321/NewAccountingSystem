import { ref, watch } from 'vue'
import { decimal, validAmount } from './accountAmounts'
import { product } from './purchaseAmounts'

function query(line) {
  return new URLSearchParams({ item: line.item, unit: line.unit, warehouse: line.warehouse,
    quantity: validAmount(line.quantity) && Number(decimal(line.quantity)) > 0 ? decimal(line.quantity) : '0' }).toString()
}

async function check(line) {
  const params = query(line)
  const response = await fetch('/api/sales/availability?' + params)
  if (!response.ok) throw new Error()
  const data = await response.json()
  if (params !== query(line)) return false
  line.available = data.available
  line.short = !data.sufficient
  return data.sufficient
}

export function saleStock(enabled, form, units, recalculate, error) {
  const checking = ref(false)
  async function updatePrice(line) {
    const item = line.item
    const unit = units(line).find(u => u.id === line.unit)
    line.pricing = !!unit
    if (!unit) return
    try {
      const response = await fetch('/api/sales/price/' + item)
      if (!response.ok) throw new Error()
      const { price } = await response.json()
      if (line.item === item && line.unit === unit.id) recalculate(line, 'unitPrice', product(price, unit.mainAmount))
    } catch {
      if (line.item === item && line.unit === unit.id) {
        recalculate(line, 'unitPrice', '')
        error.value = 'error'
      }
    } finally { if (line.item === item && line.unit === unit.id) line.pricing = false }
  }
  if (enabled) watch(() => form.lines.map(query), (_, previous, cleanup) => {
    const timers = []
    for (const [i, line] of form.lines.entries()) {
      if (previous?.[i] === query(line) && line.available != null) continue
      line.available = null
      line.short = false
      if (line.item && line.unit && line.warehouse)
        timers.push(setTimeout(() => check(line).catch(() => { error.value = 'error' }), 180))
    }
    cleanup(() => timers.forEach(clearTimeout))
  }, { immediate: true })
  async function enough() {
    if (!enabled || form.held || !form.stock) return true
    if (checking.value) return false
    checking.value = true
    try {
      if ((await Promise.all(form.lines.map(check))).every(Boolean)) return true
      error.value = 'saleShortage'
    } catch { error.value = 'error' }
    finally { checking.value = false }
    return false
  }
  return { checking, enough, updatePrice }
}
