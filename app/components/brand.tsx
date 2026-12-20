import Link from "next/link";

export function Brand({ href = "/", compact = false }: { href?: string; compact?: boolean }) {
  return (
    <Link aria-label="FinGenius, ir al inicio" className={`brand${compact ? " brand-compact" : ""}`} href={href}>
      <svg aria-hidden="true" className="brand-mark" viewBox="0 0 54 30" fill="none">
        <path
          d="M27 15C20.9 7.2 16.2 3.5 11.4 3.5 5.8 3.5 2.5 8.3 2.5 15s3.3 11.5 8.9 11.5c4.8 0 9.5-3.7 15.6-11.5Zm0 0c6.1-7.8 10.8-11.5 15.6-11.5 5.6 0 8.9 4.8 8.9 11.5s-3.3 11.5-8.9 11.5C37.8 26.5 33.1 22.8 27 15Z"
          stroke="currentColor"
          strokeWidth="2.6"
          strokeLinecap="round"
          strokeLinejoin="round"
        />
      </svg>
      <span>FinGenius</span>
    </Link>
  );
}

export function GoogleMark() {
  return (
    <svg aria-hidden="true" className="google-mark" viewBox="0 0 24 24">
      <path fill="#4285F4" d="M21.6 12.23c0-.72-.06-1.42-.18-2.09H12v3.95h5.38a4.6 4.6 0 0 1-2 3.02v2.48h3.23c1.9-1.75 2.99-4.32 2.99-7.36Z" />
      <path fill="#34A853" d="M12 22c2.7 0 4.96-.9 6.62-2.41l-3.23-2.48c-.9.6-2.04.96-3.39.96-2.61 0-4.82-1.76-5.61-4.13H3.05v2.56A10 10 0 0 0 12 22Z" />
      <path fill="#FBBC05" d="M6.39 13.94a6.02 6.02 0 0 1 0-3.88V7.5H3.05a10 10 0 0 0 0 9l3.34-2.56Z" />
      <path fill="#EA4335" d="M12 5.93c1.47 0 2.79.5 3.83 1.51l2.88-2.88C16.95 2.93 14.7 2 12 2a10 10 0 0 0-8.95 5.5l3.34 2.56C7.18 7.69 9.39 5.93 12 5.93Z" />
    </svg>
  );
}
