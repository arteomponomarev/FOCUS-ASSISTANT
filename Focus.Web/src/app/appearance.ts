import type { Model } from '../api/client'

export type Palette = Model['CustomTheme']
export const light = {
  background: '#F6F5FA',
  surface: '#FFFFFF',
  text: '#231D35',
  accent: '#5232CD',
} satisfies Palette
export const dark = {
  background: '#171421',
  surface: '#211D31',
  text: '#F0EDF7',
  accent: '#CEBCFF',
} satisfies Palette

export const themePresets = [
  { name: 'Light', mode: 'Light', palette: light },
  { name: 'Dark', mode: 'Dark', palette: dark },
  {
    name: 'Ocean',
    mode: 'Custom',
    palette: { background: '#0B1C2B', surface: '#142B3E', text: '#EAF6FF', accent: '#79C9F0' },
  },
  {
    name: 'Forest',
    mode: 'Custom',
    palette: { background: '#13231C', surface: '#1D3328', text: '#ECFAF1', accent: '#9BDBAF' },
  },
  {
    name: 'Sand',
    mode: 'Custom',
    palette: { background: '#F6EEDF', surface: '#FFFAF1', text: '#352718', accent: '#925121' },
  },
] as const satisfies readonly { name: string; mode: Model['ThemeMode']; palette: Palette }[]

export function selectedPreset(appearance: Model['AppearanceSettings']) {
  const { mode, custom } = appearance
  return themePresets.find(
    (preset) =>
      mode === preset.mode &&
      (mode !== 'Custom' ||
        (custom &&
          custom.background === preset.palette.background &&
          custom.surface === preset.palette.surface &&
          custom.text === preset.palette.text &&
          custom.accent === preset.palette.accent)),
  )
}

function luminance(color: string) {
  const channel = (index: number) => {
    const value = Number.parseInt(color.slice(index, index + 2), 16) / 255
    return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4
  }
  return channel(1) * 0.2126 + channel(3) * 0.7152 + channel(5) * 0.0722
}

function contrast(first: string, second: string) {
  const a = luminance(first)
  const b = luminance(second)
  return (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05)
}

export function readable({ background, surface, text, accent }: Palette) {
  return (
    [background, surface, text, accent].every(
      (color) => /^#[0-9a-f]{6}$/i.test(color) && color.toUpperCase() !== '#FF00FF',
    ) &&
    [background, surface].every(
      (base) => contrast(base, text) >= 4.5 && contrast(base, accent) >= 3,
    )
  )
}

export const isDark = (color: string) => luminance(color) < 0.179
export const onAccent = (color: string) => (isDark(color) ? '#FFFFFF' : '#000000')

export function customVariables(colors: Palette) {
  return {
    '--canvas': colors.background,
    '--surface': colors.surface,
    '--surface-alt': colors.surface,
    '--text': colors.text,
    '--muted': colors.text,
    '--border': colors.accent,
    '--control-border': colors.accent,
    '--primary': colors.accent,
    '--primary-hover': colors.accent,
    '--on-primary': onAccent(colors.accent),
    '--focus': colors.accent,
    '--chart': colors.accent,
    '--chart-secondary': colors.text,
    '--link': colors.text,
  }
}
