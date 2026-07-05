import { Link } from "react-router-dom";

export function AccessDeniedPage() {
  return <main className="auth-page"><section className="auth-panel panel placeholder-panel center"><h1>Access denied</h1><p className="muted">Your current role is not allowed to access this page. Server-side authorization remains required.</p><Link className="primary-button" to="/login">Return to Sign In</Link></section></main>;
}

export function SessionExpiredPage() {
  return <main className="auth-page"><section className="auth-panel panel placeholder-panel center"><h1>Session expired</h1><p className="muted">Your session timed out after inactivity. Sign in again to continue.</p><Link className="primary-button" to="/login">Sign In</Link></section></main>;
}

export function NotFoundPage() {
  return <main className="auth-page"><section className="auth-panel panel placeholder-panel center"><h1>Page not found</h1><p className="muted">The route does not exist in the AegisVault frontend skeleton.</p><Link className="primary-button" to="/login">Go Home</Link></section></main>;
}

export function GenericErrorPage() {
  return <main className="auth-page"><section className="auth-panel panel placeholder-panel center"><h1>Something went wrong</h1><p className="muted">The request could not be completed. No internal server details are displayed.</p><button className="primary-button" type="button">Retry</button></section></main>;
}

export function RateLimitedPage() {
  return <main className="auth-page"><section className="auth-panel panel placeholder-panel center"><h1>Too many requests</h1><p className="muted">Please wait before trying again.</p><Link className="primary-button" to="/login">Return to Sign In</Link></section></main>;
}
