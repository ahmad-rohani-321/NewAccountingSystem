<script setup>
import { digits } from './numberFormat'
import { computed, nextTick, onMounted, onUnmounted, ref } from 'vue'
import { useToast } from '#imports'
import { rtl, t } from './locale'
import { language } from './preferences'
import { locales, timeZone } from './calendar'

const props = defineProps({ token: String, date: Function })
const emit = defineEmits(['unread', 'reload'])
const toast = useToast()
const people = ref([])
const chats = ref([])
const selected = ref([])
const recipients = ref([])
const filter = ref('')
const dialog = ref(false)
const draft = ref('')
const attachment = ref(null)
const preview = ref('')
const removeId = ref(null)
const list = ref()
const messages = ref([])
const more = ref(false)
const loading = ref(true)
const loadingHistory = ref(false)
const sending = ref(false)
const failure = ref(false)
const jump = ref(false)
const current = computed(() => selected.value.length === 1 ? selected.value[0] : null)
const targets = computed(() => selected.value.map(id => people.value.find(p => p.id === id)).filter(Boolean))
const title = computed(() => targets.value.map(p => p.name).join(rtl.value ? '، ' : ', '))
const allowed = computed(() => targets.value.length === selected.value.length && targets.value.every(p => p.canSend))
const activePeople = computed(() => people.value.filter(p => p.canSend))
const results = computed(() => {
  const q = filter.value.trim().toLowerCase()
  const threads = chats.value.map(c => ({ ...c, person: people.value.find(p => p.id === c.peer) }))
  if (q) {
    for (const person of activePeople.value) {
      if (!threads.some(c => c.peer === person.id)) threads.push({ peer: person.id, person })
    }
  }
  return threads.filter(c => c.person && [c.person.name, c.person.userName, c.last?.text]
    .some(value => value?.toLowerCase().includes(q)))
})
const clock = computed(() => new Intl.DateTimeFormat(locales[language.value], {
  timeZone, hour: '2-digit', minute: '2-digit',
}))
const time = value => digits(clock.value.format(new Date(value.endsWith('Z') ? value : value + 'Z')))
const imageUrl = id => '/api/messaging/image/' + id
const history = (peer, params = {}) => request('history?' + new URLSearchParams({ peer, ...params }))
const thread = peer => chats.value.find(c => c.peer === peer)
const container = () => list.value?.$el
const nearEnd = el => el && el.scrollHeight - el.scrollTop - el.clientHeight < 64
let revision = 0
let poll
let readPending = false
let disposed = false
let refreshing = false

async function request(path, body, method = body ? 'POST' : 'GET') {
  const response = await fetch('/api/messaging/' + path, {
    method, body, headers: { 'X-CSRF-TOKEN': props.token }, cache: 'no-store',
  })
  if (response.status === 401 || response.status === 403) emit('reload')
  if (!response.ok) throw new Error(response.status === 400 ? 'invalid' : 'error')
  if (response.status !== 204) return response.json()
}
function notify(key = 'error') {
  toast.add({ title: t(key), color: 'error' })
}
async function read() {
  const peer = current.value
  const chat = thread(peer)
  const through = messages.value.at(-1)?.id
  if (!chat?.unread || !through || readPending || document.hidden || !document.hasFocus() ||
    !nearEnd(container()) || through < chat.last?.id) return
  readPending = true
  try {
    await request('read', new URLSearchParams({ peer, through }))
    if (thread(peer) === chat) {
      chat.unread = 0
      emit('unread', chats.value.reduce((sum, c) => sum + c.unread, 0))
    }
  } catch { failure.value = true }
  finally { readPending = false }
}
function scrollBottom() {
  const el = container()
  if (el) el.scrollTop = el.scrollHeight
  jump.value = false
  read()
}
function scrolled() {
  if (nearEnd(container())) {
    jump.value = false
    read()
  }
}

async function sync(force = false) {
  if (disposed || (refreshing && !force)) return
  const ticket = ++revision
  refreshing = true
  try {
    const data = await request('conversations')
    if (disposed || ticket !== revision) return
    const peer = current.value
    const previous = thread(peer)
    people.value = data.contacts.map(p => ({ ...p, label: p.name + ' · ' + p.userName }))
    chats.value = data.conversations
    emit('unread', data.unread)
    const next = thread(peer)
    const lastId = messages.value.at(-1)?.id
    if (peer && (force || next?.last?.id !== lastId || previous?.count !== next?.count)) {
      const follow = force || nearEnd(container())
      const appended = !force && lastId && next?.count > (previous?.count || 0)
      let data = await history(peer, appended ? { after: lastId } : {})
      if (disposed || ticket !== revision) return
      if (appended && !data.more && data.items.length === next.count - (previous?.count || 0)) {
        messages.value.push(...data.items)
      } else {
        if (appended) data = await history(peer)
        if (disposed || ticket !== revision) return
        messages.value = data.items
        more.value = data.more
      }
      await nextTick()
      if (follow) scrollBottom()
      else jump.value = true
    }
    failure.value = false
    await read()
  } catch { if (ticket === revision) failure.value = true }
  finally {
    if (ticket === revision) {
      refreshing = false
      loading.value = false
      loadingHistory.value = false
    }
  }
}
function select(ids) {
  if (sending.value) return
  dialog.value = false
  selected.value = [...ids]
  recipients.value = []
  messages.value = []
  more.value = false
  draft.value = ''
  attachment.value = null
  jump.value = false
  loadingHistory.value = !!current.value
  sync(true)
}
async function older() {
  if (loadingHistory.value || !messages.value.length) return
  const ticket = ++revision
  refreshing = false
  loadingHistory.value = true
  try {
    const data = await history(current.value, { before: messages.value[0].id })
    if (ticket !== revision || disposed) return
    const el = container()
    const bottom = el.scrollHeight - el.scrollTop
    messages.value.unshift(...data.items)
    more.value = data.more
    await nextTick()
    el.scrollTop = el.scrollHeight - bottom
  } catch { notify() }
  finally { if (ticket === revision) loadingHistory.value = false }
}
async function send() {
  if (loadingHistory.value || !allowed.value || !selected.value.length || sending.value || (!draft.value.trim() && !attachment.value)) return
  const data = new FormData()
  for (const id of selected.value) data.append('recipients', id)
  if (attachment.value) data.set('image', attachment.value)
  else data.set('text', draft.value.trim())
  sending.value = true
  try {
    await request('send', data)
    draft.value = ''
    attachment.value = null
    if (selected.value.length > 1) {
      toast.add({ title: t('sentSeparately'), color: 'success' })
      selected.value = [selected.value[0]]
    }
    await sync(true)
  } catch (e) { notify(e.message === 'invalid' ? 'invalid' : 'error') }
  finally { sending.value = false }
}
async function remove() {
  const id = removeId.value
  removeId.value = null
  try {
    await request(String(id), undefined, 'DELETE')
    await sync(true)
  } catch { notify() }
}
async function attach(file) {
  if (!file) return
  if (!['image/jpeg', 'image/png', 'image/gif', 'image/webp'].includes(file.type) || file.size > 5242880) {
    notify('imageLimit')
    return
  }
  const peer = selected.value
  try {
    const bitmap = await createImageBitmap(file)
    bitmap.close()
    if (peer === selected.value && !sending.value && !draft.value.trim()) attachment.value = file
  } catch { notify('imageLimit') }
}
function tick() {
  if (!document.hidden && !loadingHistory.value && !sending.value) sync()
}
onMounted(() => {
  sync()
  poll = setInterval(tick, 4000)
  window.addEventListener('focus', tick)
})
onUnmounted(() => {
  disposed = true
  revision++
  clearInterval(poll)
  window.removeEventListener('focus', tick)
})
</script>

<template>
  <UCard class="min-h-0 flex-1 overflow-hidden bg-elevated"
    :ui="{ body: 'flex h-full min-h-0 p-0 sm:p-0' }">
    <UContainer :class="selected.length ? 'hidden md:flex' : 'flex'"
      class="min-h-0 w-full flex-col gap-3 px-3 py-4 sm:px-3 md:w-72 md:shrink-0 md:border-e md:border-default lg:px-3 xl:w-80">
      <UContainer class="flex items-center justify-between gap-2 px-0 sm:px-0 lg:px-0">
        <UPageCard variant="naked" :title="t('messages')" />
        <UButton icon="i-lucide-message-square-plus" size="sm" :label="t('newChat')" :disabled="sending" @click="dialog = true" />
      </UContainer>
      <UInput v-model="filter" dir="auto" icon="i-lucide-search" :placeholder="t('findChat')" :aria-label="t('findChat')" />
      <UAlert v-if="failure" color="error" variant="soft" :title="t('error')" :actions="[{ label: t('retry'), onClick: () => sync(true) }]" />
      <UProgress v-if="loading" :aria-label="t('loading')" />
      <UPageList v-else class="min-h-0 gap-1 overflow-y-auto">
        <UButton v-for="chat in results" :key="chat.peer" :variant="current === chat.peer ? 'soft' : 'ghost'"
          :color="current === chat.peer ? 'primary' : 'neutral'" class="w-full justify-between gap-2 rounded-lg p-3 text-start"
          :disabled="sending" @click="select([chat.peer])">
          <UUser :avatar="{ alt: chat.person.name, src: chat.person.profilePhoto ? '/api/profile/photo/' + chat.person.profilePhoto : undefined }" :name="chat.person.name"
            :description="chat.last ? (chat.last.text ?? t('photo')) : chat.person.userName"
            class="min-w-0" :ui="{ wrapper: 'min-w-0', name: 'truncate', description: 'truncate text-xs' }" />
          <UBadge v-if="chat.unread" :label="digits(chat.unread)" size="sm" />
          <UBadge v-else-if="chat.last" :label="time(chat.last.creationDate)" color="neutral" variant="soft" size="xs" />
        </UButton>
        <UEmpty v-if="!results.length" variant="naked" icon="i-lucide-messages-square"
          :title="filter ? t('empty') : t('noChats')" />
      </UPageList>
    </UContainer>
    <UEmpty v-if="!selected.length" variant="naked" class="hidden flex-1 bg-default md:flex"
      icon="i-lucide-messages-square" :title="t('pickChat')" />
    <UContainer v-else class="flex min-h-0 min-w-0 flex-1 flex-col px-0 sm:px-0 lg:px-0">
      <UContainer class="flex items-center gap-2 border-b border-default p-3 sm:px-4 lg:px-4">
        <UButton class="md:hidden" :icon="rtl ? 'i-lucide-arrow-right' : 'i-lucide-arrow-left'" variant="ghost"
          :aria-label="t('messages')" :disabled="sending" @click="select([])" />
        <UUser :avatar="{ alt: title, src: current && targets[0]?.profilePhoto ? '/api/profile/photo/' + targets[0].profilePhoto : undefined }" :name="title" :description="current ? targets[0]?.userName : t('separate')"
          class="min-w-0" :ui="{ name: 'truncate', wrapper: 'min-w-0' }" />
      </UContainer>
      <UContainer ref="list" class="min-h-0 flex-1 space-y-3 overflow-y-auto bg-default p-3 sm:px-4 lg:px-5"
        role="log" :aria-label="t('messages')" @scroll.passive="scrolled">
        <UButton v-if="more" block variant="link" :label="t('older')" :loading="loadingHistory" @click="older" />
        <UProgress v-if="loadingHistory && !more" :aria-label="t('loading')" />
        <UEmpty v-else-if="!messages.length" variant="naked" :title="current ? t('noMessages') : t('separate')" />
        <template v-for="(msg, i) in messages" :key="msg.id">
          <USeparator v-if="!i || date(messages[i-1].creationDate) !== date(msg.creationDate)" :label="date(msg.creationDate)" />
          <UChatMessage :id="String(msg.id)" :role="msg.mine ? 'user' : 'assistant'"
            :side="msg.mine ? 'right' : 'left'" :color="msg.mine ? 'primary' : 'neutral'"
            :variant="msg.mine ? 'soft' : 'outline'" :content="msg.text || undefined"
            :ui="{ body: 'max-w-full', actions: 'opacity-100! gap-1', container: 'max-w-[85%]', content: 'whitespace-pre-wrap [unicode-bidi:plaintext] text-start [overflow-wrap:anywhere] rounded-2xl' }">
            <template v-if="msg.image" #content>
              <UButton variant="ghost" class="p-0" :aria-label="t('photo')" @click="preview = imageUrl(msg.id)">
                <UAvatar :src="imageUrl(msg.id)" :alt="t('photo')" class="size-40 rounded-xl sm:size-52" :ui="{ image: 'object-contain' }" />
              </UButton>
            </template>
            <template #actions>
              <UBadge color="neutral" size="xs" variant="soft" :label="time(msg.creationDate)" />
              <UButton v-if="msg.mine" icon="i-lucide-trash-2" :aria-label="t('deleteMessage')" color="error"
                variant="ghost" size="xs" @click="removeId = msg.id" />
            </template>
          </UChatMessage>
        </template>
      </UContainer>
      <UButton v-if="jump" block variant="soft" icon="i-lucide-arrow-down" :label="t('latest')" @click="scrollBottom" />
      <UAlert v-if="failure" color="error" :title="t('error')" class="md:hidden" />
      <UAlert v-if="!allowed" color="neutral" :title="t('inactive')" />
      <UContainer v-else class="flex items-end gap-2 border-t border-default p-3 sm:px-4 lg:px-4">
        <UFileUpload accept="image/png,image/jpeg,image/webp,image/gif" :disabled="sending || !!draft.trim()"
          class="w-auto shrink-0" @update:model-value="attach">
          <template #default="{ open }">
            <UButton icon="i-lucide-image-plus" color="neutral" variant="outline" size="lg" :title="t('imageLimit')"
              :disabled="sending || !!draft.trim()" :aria-label="t('photo')" @click="open()" />
          </template>
        </UFileUpload>
        <UChatAttachment v-if="attachment" :file="attachment" :removable="!sending" class="min-w-0 flex-1" @remove="attachment = null" />
        <UTextarea v-else v-model="draft" dir="auto" :rows="1" autoresize :maxrows="5" :maxlength="4000"
          class="min-w-0 flex-1" size="lg" :placeholder="t('writeMessage')" :aria-label="t('writeMessage')"
          :disabled="sending" @keydown.enter.exact.prevent="!$event.isComposing && send()" />
        <UButton icon="i-lucide-send" :aria-label="t('send')" :title="t('send')" size="lg"
          :ui="{ leadingIcon: 'rtl:-scale-x-100' }" :disabled="loadingHistory || (!attachment && !draft.trim())" :loading="sending" @click="send" />
      </UContainer>
    </UContainer>
    <UModal v-model:open="dialog" :title="t('newChat')" :description="t('separate')">
      <template #body>
        <USelectMenu v-model="recipients" multiple :items="activePeople" value-key="id"
          :placeholder="t('recipients')" :search-input="{ dir: 'auto', placeholder: t('search') }" class="w-full" />
        <UAlert v-if="recipients.length > 20" :title="t('maxRecipients')" color="warning" />
      </template>
      <template #footer>
        <UButton :label="t('cancel')" color="neutral" variant="ghost" @click="dialog = false" />
        <UButton :disabled="!recipients.length || recipients.length > 20" :label="t('startChat')" @click="select(recipients)" />
      </template>
    </UModal>
    <UModal :open="!!removeId" :title="t('deleteMessage')" :description="t('deleteBoth')" @update:open="!$event && (removeId = null)">
      <template #footer>
        <UButton variant="ghost" color="neutral" :label="t('cancel')" @click="removeId = null" />
        <UButton color="error" :label="t('deleteMessage')" @click="remove" />
      </template>
    </UModal>
    <UModal :open="!!preview" :title="t('photo')" @update:open="!$event && (preview = '')">
      <template #body>
        <UAvatar :src="preview" :alt="t('photo')" class="h-[60dvh] w-full rounded-lg" :ui="{ image: 'object-contain' }" />
      </template>
    </UModal>
  </UCard>
</template>
