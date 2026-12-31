import { reactive, shallowRef } from 'vue'

export const numberSettings = reactive({ accounting: 2, inventory: 2, arabic: false })
export const precisionOptions = Array.from({ length: 9 }, (_, index) => index)

export function applyNumberSettings(settings) {
  const precision = n => precisionOptions.includes(n) ? n : 2
  numberSettings.accounting = precision(settings.numberOfDecimalsAccounting)
  numberSettings.inventory = precision(settings.numberOfDecimalsInventory)
  numberSettings.arabic = settings.useArabicNumbers === true
}

export function digits(value, arabic = numberSettings.arabic) {
  return String(value).replace(/[0-9۰-۹٠-٩]/g, d => (arabic ? '۰۱۲۳۴۵۶۷۸۹' : '0123456789')[d.charCodeAt(0) & 15])
}

const formats = new Map()
export function fixed(value, places, arabic = numberSettings.arabic) {
  if (value == null || value === '') return '—'
  const key = places + ':' + arabic
  if (!formats.has(key)) formats.set(key, new Intl.NumberFormat('en', {
    numberingSystem: arabic ? 'arabext' : 'latn',
    minimumFractionDigits: places, maximumFractionDigits: places,
  }))
  // Passing decimal strings directly avoids loss of precision in large balances.
  const normalized = digits(value, false).replaceAll('٬', '').replace('٫', '.')
  if (!Number.isFinite(Number(normalized))) return value
  return formats.get(key).format(/^-0(?:\.0*)?$/.test(normalized) ? '0' : normalized)
}

export const money = value => fixed(value, numberSettings.accounting)
export const quantity = value => fixed(value, numberSettings.inventory)

export function normalizeInput(value) {
  const text = digits(value ?? '', false).replace(/[\u061c\u200e\u200f]/g, '')
    .replaceAll('−', '-').replaceAll('٫', '.').trim()
  // Strip grouping only when it is unambiguous, never turn "1,5" into 15.
  return /^[+-]?\d{1,3}(?:[,٬]\d{3})+(?:\.\d*)?$/.test(text) ? text.replace(/[,٬]/g, '') : text
}

export function inputText(value, kind, editing) {
  const raw = normalizeInput(value)
  if (!editing && kind !== 'number' && /^[+-]?(?:\d+(?:\.\d*)?|\.\d+)$/.test(raw)) {
    return kind === 'inventory' ? quantity(raw) : money(raw)
  }
  return digits(raw).replace('.', numberSettings.arabic ? '٫' : '.')
}

// Bind native UInput without writing a rounded display value back to the form.
export function useNumericField() {
  const active = shallowRef()
  return (target, key, kind = 'accounting', update) => {
    const editing = active.value?.target === target && active.value.key === key
    return {
      modelValue: inputText(target[key], kind, editing),
      inputmode: kind === 'number' ? 'numeric' : 'decimal',
      dir: 'ltr',
      class: 'tabular-nums',
      placeholder: inputText('0', kind, false),
      onFocus() { active.value = { target, key } },
      onBlur() { active.value = undefined },
      // Identical numeric input can leave the model unchanged, so Vue may skip rendering.
      onInputCapture(event) {
        if (event.isComposing) return
        const input = event.target
        const raw = input.value
        const text = inputText(raw, kind, true)
        if (raw === text) return
        const caret = input.selectionStart
        const position = caret - (raw.length - text.length)
        input.value = text
        input.setSelectionRange(Math.max(0, position), Math.max(0, position))
      },
      'onUpdate:modelValue'(value) {
        const normalized = normalizeInput(value)
        if (update) update(target, key, normalized)
        else target[key] = normalized
      },
    }
  }
}
const inventory = new Set(['quantity', 'minimumQuantity', 'baseQty', 'stockRemaining', 'baseChange', 'inbound', 'outbound',
  'otherMovements', 'netAdjustments', 'movement12', 'movement4', 'movement9', 'entry6', 'entry5', 'entry9', 'entry10'])
const accounting = new Set(['balance', 'debit', 'credit', 'price', 'stockPrice', 'salePrice', 'unitPrice', 'basePrice',
  'totalAmount', 'paid', 'receivedAmount', 'remainingAmount', 'profit', 'net', 'startBalance', 'endBalance',
  'currencyAmount', 'reportChange', 'assets', 'liabilities', 'equity', 'liabilitiesAndEquity'])
const counts = new Set(['id', 'number', 'lineCount', 'docCount', 'reportCount', 'elapsedDays', 'completedCount',
  'holdCount', 'refundedCount', 'stockAffectedCount', 'accounts', 'records'])

export function numberKind(key, table) {
  if (key === 'reportOpening' || key === 'reportClosing')
    return ['WarehouseActivity', 'stockSummary'].includes(table) ? 'inventory' : 'accounting'
  if (inventory.has(key)) return 'inventory'
  if (accounting.has(key)) return 'accounting'
  if (counts.has(key)) return 'count'
}

export function displayValue(key, value, table) {
  if (value == null || value === '') return value
  const kind = numberKind(key, table)
  if (kind === 'accounting') return money(value)
  if (kind === 'inventory') return quantity(value)
  if (kind === 'count' || key === 'date') return digits(value)
  return value
}

export function displayColumn(accessorKey, header) {
  return { accessorKey, header, cell: ({ getValue }) => displayValue(accessorKey, getValue()) }
}
