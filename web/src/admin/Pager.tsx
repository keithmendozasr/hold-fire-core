import type { PageOf } from '../api/admin.ts';

type PagerProps = {
  page: PageOf<unknown>;
  onChange: (number: number) => void;
};

export default function Pager({ page, onChange }: PagerProps)
{
  const last = Math.max(1, Math.ceil(page.total / page.size));

  if (last === 1)
  {
    return null;
  }

  return (
    <nav className="actions" aria-label="Pages">
      <button type="button" className="button" disabled={page.number <= 1} onClick={() => onChange(page.number - 1)}>Previous</button>
      <span className="page-number">Page {page.number} of {last}</span>
      <button type="button" className="button" disabled={page.number >= last} onClick={() => onChange(page.number + 1)}>Next</button>
    </nav>
  );
}
