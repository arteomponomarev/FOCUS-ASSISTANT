const browser = navigator.userAgent.includes('Edg/') ? 'msedge' : 'chrome'
let port
let timer

async function activeHost() {
  const window = await chrome.windows.getLastFocused()
  if (!window.focused || window.incognito || window.type !== 'normal') return ''
  const [tab] = await chrome.tabs.query({ active: true, windowId: window.id })
  if (!tab?.url || tab.incognito) return ''
  const url = new URL(tab.url)
  return ['https:', 'http:'].includes(url.protocol) ? url.hostname : ''
}

function connect() {
  if (port) return
  const channel = chrome.runtime.connectNative('com.focusassistant.browser')
  port = channel
  channel.onDisconnect.addListener(() => {
    void chrome.runtime.lastError
    clearTimeout(timer)
    port = undefined
    chrome.action.setBadgeText({ text: '!' })
  })
  channel.onMessage.addListener(async (allowed) => {
    if (allowed) {
      const host = await activeHost().catch(() => '')
      if (port !== channel) return
      channel.postMessage(host)
    }
    chrome.action.setBadgeText({ text: allowed ? 'ON' : '' })
    timer = setTimeout(() => {
      if (port === channel) channel.postMessage(browser)
    }, allowed ? 400 : 1000)
  })
  channel.postMessage(browser)
}

chrome.runtime.onInstalled.addListener(connect)
chrome.runtime.onStartup.addListener(connect)
chrome.action.onClicked.addListener(connect)
