import { useEffect, useRef, useState } from 'react';
import { useApi } from '../api/ApiContext.ts';

type ImageViewProps = {
  attemptId: string;
  imageUrl: string;
  displayTimeMs: number;
  onHidden: () => void;
  onFailed: (failure: unknown) => void;
};

/**
 * The display time runs from the render report, not from Ready, so a slow download does not use it up (PRD 0004 2.1).
 * The image stays hidden until it has loaded, so a slow connection cannot paint it bit by bit before the timer starts.
 * The server keeps its own clock; this timer only decides when the page stops showing the image.
 */
export default function ImageView({ attemptId, imageUrl, displayTimeMs, onHidden, onFailed }: ImageViewProps)
{
  const api = useApi();
  const [renderedAt, setRenderedAt] = useState<number | null>(null);
  const reported = useRef(false);

  function handleLoad()
  {
    if (reported.current)
    {
      return;
    }

    reported.current = true;
    setRenderedAt(performance.now());
    api.rendered(attemptId).catch(onFailed);
  }

  useEffect(() =>
  {
    if (renderedAt === null)
    {
      return undefined;
    }

    const timer = setTimeout(onHidden, displayTimeMs);

    return () => clearTimeout(timer);
  }, [renderedAt, displayTimeMs, onHidden]);

  return (
    <div className="image-overlay">
      <img
        src={api.imageSrc(imageUrl)}
        className={renderedAt === null ? 'loading' : undefined}
        alt="The scenario scene"
        draggable={false}
        onLoad={handleLoad}
        onError={() => onFailed(new Error('The image did not load.'))} />
    </div>
  );
}
