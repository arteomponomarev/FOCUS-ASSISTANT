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
  const name = `FocusAssistant-${version}-win-x64.zip`
  const zip = release.assets.find((asset) => asset.name === name)
  if (!zip || !release.assets.some((asset) => asset.name === name + '.sha256'))
    throw new Error('Desktop release is incomplete')
  const base = `${releases}/download/${release.tag_name}/`
  return {
    version,
    bytes: zip.size,
    date: release.published_at,
    url: base + name,
    checksum: base + name + '.sha256',
    sha256: zip.digest?.match(/^sha256:([a-f0-9]{64})$/)?.[1],
  }
}
