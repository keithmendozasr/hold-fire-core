import { useEffect, useRef } from 'react';

/** Takes focus when it appears, so a screen reader announces a screen that changed without a click. */
export default function ScreenHeading({ children }: { children: string })
{
  const heading = useRef<HTMLHeadingElement>(null);

  useEffect(() => heading.current?.focus(), []);

  return <h1 ref={heading} tabIndex={-1}>{children}</h1>;
}
