import { asset } from '../common/asset'
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { errorCode, resetPassword, signIn, signUp, type UserProfile } from './authService'
import { isEmailValid, messages, MIN_PASSWORD_LENGTH } from './messages'

type Mode = 'login' | 'register' | 'reset'

const titles: Record<Mode, string> = {
  login: messages.loginTitle,
  register: messages.registerTitle,
  reset: messages.resetTitle,
}

interface Props {
  onSignedUp: (profile: UserProfile) => void
  // Closes the panel without signing in
  onClose: () => void
  // Why signing in is needed (ex: to create a character). Shown above the form
  reason?: string
  // A video of what can be made once signed in (ex: how a character is made), beside the form
  video?: string
  initialMode?: 'login' | 'register'
}

// Login, sign up and password reset by email, like the email panel of the app (LoginManager).
// A panel over the home: it closes by itself once the user is signed in
export function AuthScreen({ onSignedUp, onClose, reason, video, initialMode = 'login' }: Props) {
  const [mode, setMode] = useState<Mode>(initialMode)
  const [username, setUsername] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [feedback, setFeedback] = useState('')
  const [submitting, setSubmitting] = useState(false)

  function goTo(next: Mode) {
    setMode(next)
    setUsername('')
    setEmail('')
    setPassword('')
    setFeedback('')
  }

  async function handleSubmit(e: FormEvent) {
    e.preventDefault()
    if (submitting) return

    if (mode === 'register') {
      if (username.trim() === '') return setFeedback(messages.usernameMissing)
      if (!isEmailValid(email)) return setFeedback(messages.emailInvalid)
      if (password.length < MIN_PASSWORD_LENGTH) return setFeedback(messages.passwordShort)
    }

    setSubmitting(true)
    setFeedback(messages.sending)
    try {
      if (mode === 'login') {
        await signIn(email, password)
        setFeedback(messages.connected)
      } else if (mode === 'register') {
        const profile = await signUp(username, email, password)
        setFeedback(messages.signUpDone)
        onSignedUp(profile)
      } else {
        await resetPassword(email)
        setFeedback(messages.resetSent(email.trim()))
      }
    } catch (error) {
      setFeedback(errorMessage(mode, errorCode(error)))
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className="screen auth-screen auth-overlay" role="dialog" aria-modal="true" aria-label="Ingresar">
      <button type="button" className="player-close" onClick={onClose} aria-label="Cerrar">
        <svg viewBox="0 0 24 24" width="26" height="26" aria-hidden="true">
          <path d="M6 6l12 12M18 6L6 18" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" />
        </svg>
      </button>

      <div className={video ? 'auth-layout has-video' : 'auth-layout'}>
      {video && <SignInVideo src={video} />}
      <div className="auth-main">
      <img className="logo" src={asset('images/logo-orange.png')} alt="Fabulab" />

      <form className="auth-form" onSubmit={handleSubmit} noValidate>
        {reason && <p className="auth-reason">{reason}</p>}
        <p className="auth-title">{titles[mode]}</p>

        {mode === 'register' && (
          <input
            className="field"
            type="text"
            placeholder="nombre de usuario"
            autoComplete="nickname"
            value={username}
            onChange={(e) => setUsername(e.target.value)}
          />
        )}

        <input
          className="field"
          type="email"
          placeholder="correo electrónico"
          autoComplete="email"
          inputMode="email"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
        />

        {mode !== 'reset' && (
          <div className="password-field">
            <input
              className="field"
              type={showPassword ? 'text' : 'password'}
              placeholder="contraseña"
              autoComplete={mode === 'register' ? 'new-password' : 'current-password'}
              value={password}
              onChange={(e) => setPassword(e.target.value)}
            />
            <button
              type="button"
              className={`password-toggle ${showPassword ? 'is-on' : ''}`}
              aria-label={showPassword ? 'Ocultar contraseña' : 'Mostrar contraseña'}
              aria-pressed={showPassword}
              onClick={() => setShowPassword((v) => !v)}
            >
              <img src={asset('images/eye-open.png')} alt="" />
            </button>
          </div>
        )}

        <button className="button button-primary" type="submit" disabled={submitting}>
          {mode === 'login' ? 'Ingresar' : mode === 'register' ? 'Registrarme' : 'Enviar'}
        </button>

        <p className="feedback" role="status" aria-live="polite">{feedback}</p>
      </form>

      <nav className="auth-nav">
        {mode !== 'login' && (
          <button className="button button-nav" type="button" onClick={() => goTo('login')}>
            Ingresar
          </button>
        )}
        {mode !== 'register' && (
          <button className="button button-nav" type="button" onClick={() => goTo('register')}>
            Registro
          </button>
        )}
        {mode !== 'reset' && (
          <button className="button button-nav" type="button" onClick={() => goTo('reset')}>
            Olvidé mi contraseña
          </button>
        )}
      </nav>
      </div>
      </div>
    </div>
  )
}

// The video plays with its sound. Browsers may refuse to start a video with sound by itself (ex: Safari): then it
// plays muted, with a button to turn the sound on
function SignInVideo({ src }: { src: string }) {
  const ref = useRef<HTMLVideoElement>(null)
  const [muted, setMuted] = useState(false)

  useEffect(() => {
    const video = ref.current
    if (!video) return
    video.muted = false
    setMuted(false)
    video.play().catch(() => {
      video.muted = true
      setMuted(true)
      video.play().catch(() => {})
    })
  }, [src])

  function toggleSound() {
    const video = ref.current
    if (!video) return
    video.muted = !video.muted
    setMuted(video.muted)
    if (video.paused) video.play().catch(() => {})
  }

  return (
    <div className="auth-video">
      <video ref={ref} src={src} loop playsInline />
      <button
        type="button"
        className="auth-video-sound"
        onClick={toggleSound}
        aria-label={muted ? 'Activar sonido' : 'Silenciar'}
      >
        <svg viewBox="0 0 24 24" width="22" height="22" aria-hidden="true">
          <path d="M4 9h4l5-4v14l-5-4H4z" fill="currentColor" />
          {muted ? (
            <path d="M16 9l5 6M21 9l-5 6" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" />
          ) : (
            <path d="M16 8.5a5 5 0 010 7M18.5 6a8.5 8.5 0 010 12" stroke="currentColor" strokeWidth="2" fill="none" strokeLinecap="round" />
          )}
        </svg>
      </button>
    </div>
  )
}

function errorMessage(mode: Mode, code: string): string {
  if (mode === 'login') return messages.loginFailed
  if (mode === 'reset') return messages.resetFailed
  if (code === 'auth/email-already-in-use') return messages.emailInUse
  if (code === 'auth/invalid-email') return messages.emailInvalid
  if (code === 'auth/weak-password') return messages.passwordShort
  return messages.signUpFailed
}
