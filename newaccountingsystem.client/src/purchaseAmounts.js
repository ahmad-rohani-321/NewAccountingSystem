import { decimal, validAmount } from './accountAmounts.js'

// Keep entered decimal amounts exact through multiplication, manual overrides and summation.
function parts(value) {
  const [whole, fraction = ''] = (validAmount(value) ? decimal(value) : '0').split('.')
  return [BigInt(whole + fraction || '0'), fraction.length]
}
function format(value, scale) {
  if (!scale) return String(value)
  const digits = (value < 0 ? -value : value).toString().padStart(scale + 1, '0')
  return (value < 0 ? '-' : '') + digits.slice(0, -scale) + ('.' + digits.slice(-scale)).replace(/\.?0+$/, '')
}
export function product(quantity, price) {
  const [a, x] = parts(quantity)
  const [b, y] = parts(price)
  return format(a * b, x + y)
}
export function sum(values) {
  const terms = values.map(parts)
  const scale = terms.reduce((n, [, s]) => Math.max(n, s), 0)
  return format(terms.reduce((n, [a, s]) => n + a * 10n ** BigInt(scale - s), 0n), scale)
}
export function remaining(total, paid) {
  return sum([total, product(paid, -1)])
}
