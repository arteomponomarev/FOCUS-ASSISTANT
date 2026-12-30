import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import test from 'node:test'
import vm from 'node:vm'

const source = readFileSync(new URL('../worker.js', import.meta.url), 'utf8')

function load({ url, focused = true, incognito = false, edge = false }) {
  const messages = []
  let receive
  let start
  let queries = 0
  const channel = {
    postMessage: (value) => messages.push(value),
    onMessage: { addListener: (handler) => (receive = handler) },
    onDisconnect: { addListener: () => {} },
  }
  const chrome = {
    runtime: {
      connectNative: () => channel,
      onInstalled: { addListener: (handler) => (start = handler) },
      onStartup: { addListener: () => {} },
    },
    windows: { getLastFocused: async () => ({ id: 1, focused, incognito, type: 'normal' }) },
    tabs: {
      query: async (filter) => {
        queries++
        assert.equal(filter.active, true)
        assert.equal(filter.windowId, 1)
        return [{ url }]
      },
    },
    action: { onClicked: { addListener: () => {} }, setBadgeText: () => {} },
  }
  vm.runInNewContext(source, {
    chrome,
    URL,
    navigator: { userAgent: edge ? 'Edg/120' : 'Chrome/120' },
    setTimeout: () => 1,
  })
  start()
  return { messages, request: receive, queries: () => queries }
}

test('permission is required before reading an active tab', async () => {
  const browser = load({ url: 'https://example.org/' })
  await browser.request(false)
  assert.equal(browser.queries(), 0)
  assert.deepEqual(browser.messages, ['chrome'])
})

test('only the hostname goes to the Windows host', async () => {
  const browser = load({ url: 'https://www.youtube.com/watch?v=example#test', edge: true })
  await browser.request(true)
  assert.deepEqual(browser.messages, ['msedge', 'www.youtube.com'])
})

test('background, private and internal tabs do not contribute a hostname', async () => {
  for (const options of [{ focused: false }, { incognito: true }, { url: 'chrome://settings' }]) {
    const browser = load({ url: 'https://example.org', ...options })
    await browser.request(true)
    assert.deepEqual(browser.messages, ['chrome', ''])
  }
})
