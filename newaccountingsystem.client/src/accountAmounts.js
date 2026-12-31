export function accountListing(records, fields, display, search, key, descending, language) {
  const terms = search.trim().toLowerCase().split(/\s+/)
  const matches = !search.trim() ? records.slice() : records.filter(row => {
    const text = fields.map(k => display(k, row[k])).join(' ').toLowerCase()
    return terms.every(term => text.includes(term))
  })
  if (!key) return matches
  const collator = new Intl.Collator(language, { numeric: true, sensitivity: 'base' })
  const value = row => key === 'date' ? row[key] : display(key, row[key])
  return matches.sort((a, b) => {
    const order = ['balance', 'currencyAmount', 'id'].includes(key)
      ? Number(a[key]) - Number(b[key]) : collator.compare(value(a), value(b))
    return descending ? -order : order
  })
}

export function decimal(value) {
  const normalized = String(value ?? '').trim().replace(/[۰-۹٠-٩]/g, digit => String(digit.charCodeAt(0) & 15))
    .replace('٫', '.').replace('−', '-')
  return normalized || '0'
}

export function validAmount(value) {
  return /^[+-]?(?:\d+(?:\.\d*)?|\.\d+)$/.test(decimal(value))
}
