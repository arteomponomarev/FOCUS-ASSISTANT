import { useState } from 'react'
import type { CSSProperties } from 'react'
import type { Model } from '../../api/client'
import { customVariables, isDark, light, selectedPreset, themePresets } from '../../app/appearance'
import { Button, Section } from '../../ui/primitives'
import { MutationFeedback, PendingData } from './shared'
import { useAppearanceQuery, useSaveAppearanceMutation } from './data'

export default function Appearance() {
  const query = useAppearanceQuery()
  const [save, request] = useSaveAppearanceMutation()
  const [draft, setDraft] = useState<Model['AppearanceSettings']>()
  return (
    <Section title="Account appearance">
      <PendingData query={query}>
        {(saved) => {
          const current =
            request.data && request.data.revision > saved.revision ? request.data : saved
          const selection = draft ?? current
          const preset = selectedPreset(selection)
          const colors = preset?.palette ?? selection.custom ?? light
          const stale = selection.revision < current.revision
          return (
            <form
              className="form-stack"
              onSubmit={async (event) => {
                event.preventDefault()
                if (!draft || stale || request.isLoading) return
                const result = await save(selection)
                if ('data' in result) setDraft(undefined)
              }}
            >
              <p>Changes apply to your desktop app, avatar and website.</p>
              <fieldset className="theme-fieldset">
                <legend>Theme</legend>
                <div className="theme-options">
                  {themePresets.map(({ name, mode, palette }) => (
                    <label className="theme-option" key={name}>
                      <input
                        type="radio"
                        name="theme"
                        value={name}
                        checked={preset?.name === name}
                        disabled={request.isLoading}
                        onChange={() => {
                          request.reset()
                          setDraft(
                            selectedPreset(current)?.name === name
                              ? undefined
                              : {
                                  mode,
                                  custom: mode === 'Custom' ? palette : null,
                                  revision: current.revision,
                                },
                          )
                        }}
                      />
                      <span>{name}</span>
                      <span
                        aria-hidden="true"
                        className="theme-swatch"
                        style={customVariables(palette) as CSSProperties}
                      />
                    </label>
                  ))}
                </div>
              </fieldset>
              <div
                className="appearance-preview"
                style={customVariables(colors) as CSSProperties}
                data-tone={isDark(colors.background) ? 'dark' : 'light'}
              >
                <div>
                  <strong>Focus session</strong>
                  <span>25:00</span>
                  <span className="appearance-action">Start session</span>
                </div>
              </div>
              {stale && (
                <p role="status">
                  Appearance changed on another client. Load the saved version to continue.
                </p>
              )}
              <MutationFeedback error={request.error} saved={request.isSuccess && !draft} />
              <div className="actions">
                <Button type="submit" busy={request.isLoading} disabled={stale || !draft}>
                  Save theme
                </Button>
                {draft && (
                  <Button
                    type="button"
                    kind="secondary"
                    onClick={() => {
                      request.reset()
                      setDraft(undefined)
                    }}
                  >
                    Load saved theme
                  </Button>
                )}
              </div>
            </form>
          )
        }}
      </PendingData>
    </Section>
  )
}
