<script setup>
import { digits, numberSettings } from './numberFormat'
import { ref } from 'vue'
import { today } from '@internationalized/date'
import { calendar, language } from './preferences'
import { calendarDate, formatDate, locales, timeZone, dateText, readDate } from './calendar'

defineProps({ label: String })
const value = defineModel({ type: String, required: true })
const open = ref(false)
const current = () => calendarDate(today(timeZone).toString(), calendar.value)
// Some browsers fall back to English weekday names for Afghan locales.
const weekdays = {
  ps: { Sat: 'شن', Sun: 'یک', Mon: 'دو', Tue: 'در', Wed: 'څل', Thu: 'پن', Fri: 'جم' },
  fa: { Sat: 'ش', Sun: 'ی', Mon: 'د', Tue: 'س', Wed: 'چ', Thu: 'پ', Fri: 'ج' },
}
function pick(date) {
  if (!date) return
  value.value = dateText(date)
  open.value = false
}
</script>

<template>
  <UFieldGroup class="w-full">
    <UInput :model-value="digits(value)" @update:model-value="value = digits($event, false)" dir="ltr" autocomplete="off" placeholder="YYYY-MM-DD" class="grow min-w-0" />
    <UPopover v-model:open="open" :content="{ align: 'end' }">
      <UButton type="button" color="neutral" variant="outline" icon="i-lucide-calendar-days" :aria-label="label" />
      <template #content>
        <UCalendar :key="calendar + language" :model-value="readDate(value, calendar) || current()"
          :locale="locales[language] + '-u-ca-' + calendar + '-nu-' + (numberSettings.arabic ? 'arabext' : 'latn')" weekday-format="short" :week-starts-on="6" prevent-deselect
          class="p-3" @update:model-value="pick">
          <template #heading="{ date }">{{ digits(formatDate(date, language, false)) }}</template>
          <template #week-day="{ day }">{{ weekdays[language]?.[day] ?? (language === 'fa' ? day.slice(0, 1) : day) }}</template>
        </UCalendar>
      </template>
    </UPopover>
  </UFieldGroup>
</template>
