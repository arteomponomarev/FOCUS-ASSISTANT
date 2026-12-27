import { Download as DownloadIcon } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { Brand, useSignedIn } from '../../app/layout'
import { ThemeToggle } from '../../app/theme'
import { desktopRelease, releases, releasesApi } from './release'

export default function Download() {
  const signedIn = useSignedIn()
  const [release, setRelease] = useState<ReturnType<typeof desktopRelease> | null>()
  useEffect(() => {
    const request = new AbortController()
    const timeout = setTimeout(() => request.abort('timeout'), 8000)
    void fetch(releasesApi, { signal: request.signal })
      .then(async (response) => {
        if (!response.ok) throw new Error('Release unavailable')
        return desktopRelease(await response.json())
      })
      .then(setRelease)
      .catch(() => {
        if (!request.signal.aborted || request.signal.reason === 'timeout') setRelease(null)
      })
      .finally(() => clearTimeout(timeout))
    return () => {
      request.abort()
      clearTimeout(timeout)
    }
  }, [])
  return (
    <div className="download-layout">
      <header className="download-header">
        <Brand />
        <div className="workspace-tools">
          <Link className="button ghost" to={signedIn ? '/dashboard' : '/login'}>
            {signedIn ? 'Back to workspace' : 'Sign in'}
          </Link>
          <ThemeToggle />
        </div>
      </header>
      <main className="download-card card" id="main-content">
        <h1>Focus Assistant for Windows</h1>
        <p>
          Run focus sessions from your desktop. Add the companion avatar, activity summaries and
          optional local camera observations.
        </p>
        <p>
          Windows 11 (64-bit) · {release?.installer ? 'Installer' : 'Portable ZIP'} · Camera access
          is optional
        </p>
        {release ? (
          <>
            <div className="download-actions">
              <a className="button primary" href={release.url}>
                <DownloadIcon size={20} aria-hidden="true" /> Download for Windows
              </a>
              <a href={release.checksum}>SHA-256 checksum</a>
            </div>
            {release.portable && (
              <div className="download-actions">
                <a href={release.portable.url}>Portable ZIP</a>
                <a href={release.portable.checksum}>ZIP checksum</a>
              </div>
            )}
            <p>
              Version {release.version} ·{' '}
              {new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeZone: 'UTC' }).format(
                new Date(release.date),
              )}{' '}
              · {Math.ceil(release.bytes / 1024 / 1024)} MiB
            </p>
            {release.sha256 && (
              <details>
                <summary>File integrity</summary>
                <code>{release.sha256}</code>
              </details>
            )}
          </>
        ) : (
          <p role="status">
            {release === null ? (
              <>
                The Windows build is unavailable. <a href={releases}>Check GitHub Releases</a>.
              </>
            ) : (
              'Checking for the latest Windows release…'
            )}
          </p>
        )}
        <h2>Get started</h2>
        <ol>
          <li>If Focus Assistant is already running, exit it from the Windows system tray.</li>
          <li>
            {release?.installer ? (
              <>
                Run <code>FocusAssistantSetup.exe</code>, then open Focus Assistant from the Start
                menu.
              </>
            ) : (
              <>
                Extract the entire ZIP into a new folder and open <code>Focus.Desktop.exe</code>.
              </>
            )}
          </li>
          <li>Sign in with your Focus Assistant account and start or select a session.</li>
        </ol>
        <p>
          The current package is unsigned. Windows may show a SmartScreen warning. Check the source
          and file checksum before opening it.
        </p>
      </main>
    </div>
  )
}
