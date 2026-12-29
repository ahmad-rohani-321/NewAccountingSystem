export function decimal(value) {
  const normalized = String(value ?? '').trim().replace(/[۰-۹٠-٩]/g, digit => String(digit.charCodeAt(0) & 15))
    .replace('٫', '.').replace('−', '-')
  return normalized || '0'
}

export function validAmount(value) {
  return /^[+-]?(?:\d+(?:\.\d*)?|\.\d+)$/.test(decimal(value))
}
