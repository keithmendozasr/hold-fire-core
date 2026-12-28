import type { ReactNode } from 'react';
import { disclaimerText } from './disclaimer.ts';

type PageProps = {
  children: ReactNode;
  nav?: ReactNode;
  showDisclaimer?: boolean;
};

export default function Page({ children, nav, showDisclaimer = true }: PageProps)
{
  return (
    <>
      <header className="app">
        <div className="wrap">
          <span className="brand">
            <img src="/favicon.svg" alt="" />
            Hold Fire
          </span>
          {nav}
        </div>
      </header>
      <main className="wrap">{children}</main>
      {showDisclaimer && (
        <footer className="app">
          <p className="wrap">{disclaimerText}</p>
        </footer>
      )}
    </>
  );
}
