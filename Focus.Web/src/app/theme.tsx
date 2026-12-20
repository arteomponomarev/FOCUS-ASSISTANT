import { Moon, Sun } from 'lucide-react'
import { useLayoutEffect } from 'react'
import { useAppearanceQuery, useSaveAppearanceMutation } from '../features/settings/data'
import { customVariables, isDark, readable } from './appearance'
import { useAppDispatch, useAppSelector } from './hooks'
import { themeKey, themeToggled } from './ui'

export function useAccountAppearance() {
  const local = useAppSelector((state) => state.ui.theme)
  const signedIn = useAppSelector((state) => state.auth.signedIn)
  const { currentData } = useAppearanceQuery(undefined, { skip: !signedIn, pollingInterval: 10000 })
  const custom = currentData?.mode === 'Custom' ? currentData.custom : undefined
  const theme =
    custom && readable(custom)
      ? isDark(custom.background)
        ? 'dark'
        : 'light'
      : currentData?.mode === 'Dark'
        ? 'dark'
        : currentData?.mode === 'Light'
          ? 'light'
          : local
  useLayoutEffect(() => {
    const root = document.documentElement
    root.dataset.theme = theme
    if (!custom || !readable(custom)) return
    const tokens = Object.entries(customVariables(custom))
    for (const [key, value] of tokens) root.style.setProperty(key, value)
    return () => {
      for (const [key] of tokens) root.style.removeProperty(key)
    }
  }, [theme, custom])
  useLayoutEffect(() => {
    try {
      localStorage.setItem(themeKey, local)
    } catch {
      /* Theme persistence is optional. */
    }
  }, [local])
}

export function ThemeToggle() {
  const local = useAppSelector((state) => state.ui.theme)
  const signedIn = useAppSelector((state) => state.auth.signedIn)
  const dispatch = useAppDispatch()
  const { currentData, isError } = useAppearanceQuery(undefined, { skip: !signedIn })
  const [save, change] = useSaveAppearanceMutation()
  const theme =
    currentData?.mode === 'Dark' ||
    (currentData?.mode === 'Custom' && currentData.custom && isDark(currentData.custom.background))
      ? 'dark'
      : currentData
        ? 'light'
        : local
  return (
    <button
      className="button ghost icon-button"
      type="button"
      aria-label={theme === 'dark' ? 'Switch to light theme' : 'Switch to dark theme'}
      disabled={change.isLoading || (signedIn && !currentData && !isError)}
      title={change.isError ? 'Theme could not be saved. Check Settings → Appearance.' : undefined}
      onClick={() => {
        if (currentData)
          void save({
            mode: theme === 'dark' ? 'Light' : 'Dark',
            custom: null,
            revision: currentData.revision,
          })
        else if (!signedIn || isError) dispatch(themeToggled())
      }}
    >
      {theme === 'dark' ? (
        <Sun size={21} aria-hidden="true" />
      ) : (
        <Moon size={21} aria-hidden="true" />
      )}
    </button>
  )
}
