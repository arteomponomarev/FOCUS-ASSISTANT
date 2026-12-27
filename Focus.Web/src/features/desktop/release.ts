import { z } from 'zod'

export const releases = 'https://github.com/arteomponomarev/FOCUS-ASSISTANT/releases'
export const releasesApi =
  'https://api.github.com/repos/arteomponomarev/FOCUS-ASSISTANT/releases/latest'
const releasePayload = z.object({
  tag_name: z.string().regex(/^desktop-v\d+\.\d+\.\d+$/),
  draft: z.literal(false),
  prerelease: z.literal(false),
  published_at: z.iso.datetime(),
  assets: z.array(
    z.object({
      name: z.string(),
      size: z.number().int().positive(),
      state: z.literal('uploaded'),
      digest: z.string().nullish(),
    }),
  ),
})

export function desktopRelease(raw: unknown) {
  const release = releasePayload.parse(raw)
  const version = release.tag_name.slice('desktop-v'.length)
  const base = `${releases}/download/${release.tag_name}/`
  function asset(name: string) {
    const file = release.assets.find((entry) => entry.name === name)
    const checksum = release.assets.find((entry) => entry.name === name + '.sha256')
    if (!file || !checksum) return undefined
    return {
      bytes: file.size,
      url: base + name,
      checksum: base + name + '.sha256',
      sha256: file.digest?.match(/^sha256:([a-f0-9]{64})$/)?.[1],
    }
  }
  const installer = asset('FocusAssistantSetup.exe')
  const portable = asset(`FocusAssistant-${version}-win-x64.zip`)
  const primary = installer ?? portable
  if (!primary) throw new Error('Desktop release is incomplete')
  return {
    version,
    date: release.published_at,
    ...primary,
    installer: !!installer,
    portable: installer ? portable : undefined,
  }
}
