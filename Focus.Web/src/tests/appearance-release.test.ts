import { describe, expect, it } from 'vitest'
import { dark, light, onAccent, readable, selectedPreset, themePresets } from '../app/appearance'
import { desktopRelease } from '../features/desktop/release'

describe('shared palettes', () => {
  it('validates and recognizes each named preset when loaded from an account', () => {
    expect(themePresets.map(({ name }) => name)).toEqual([
      'Light',
      'Dark',
      'Ocean',
      'Forest',
      'Sand',
    ])
    for (const preset of themePresets) {
      expect(readable(preset.palette)).toBe(true)
      expect(
        selectedPreset({
          mode: preset.mode,
          revision: 1,
          custom: preset.mode === 'Custom' ? preset.palette : null,
        })?.name,
      ).toBe(preset.name)
    }
    expect(readable({ ...dark, text: dark.background })).toBe(false)
    expect(readable({ ...light, accent: '#FF00FF' })).toBe(false)
    expect(onAccent(light.accent)).toBe('#FFFFFF')
    expect(onAccent(dark.accent)).toBe('#000000')
  })
})

describe('Windows release metadata', () => {
  it('requires both stable release assets and constructs a trusted download URL', () => {
    const raw = {
      tag_name: 'desktop-v0.3.0',
      draft: false,
      prerelease: false,
      published_at: '2026-12-20T20:00:00Z',
      assets: [
        { name: 'FocusAssistant-0.3.0-win-x64.zip', size: 101, state: 'uploaded' },
        { name: 'FocusAssistant-0.3.0-win-x64.zip.sha256', size: 88, state: 'uploaded' },
      ],
    }
    const installer = { name: 'FocusAssistantSetup.exe', size: 202, state: 'uploaded' }
    const full = {
      ...raw,
      assets: [...raw.assets, installer, { ...installer, name: installer.name + '.sha256' }],
    }
    expect(desktopRelease(full)).toMatchObject({
      installer: true,
      bytes: 202,
      portable: { bytes: 101 },
    })
    expect(desktopRelease({ ...raw, assets: [...raw.assets, installer] }).installer).toBe(false)
    expect(desktopRelease(raw)).toMatchObject({ version: '0.3.0', bytes: 101 })
    expect(new URL(desktopRelease(raw).url).host).toBe('github.com')
    expect(() => desktopRelease({ ...raw, prerelease: true })).toThrow()
    expect(() => desktopRelease({ ...raw, assets: raw.assets.slice(0, 1) })).toThrow()
  })
})
