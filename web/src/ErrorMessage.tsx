export default function ErrorMessage({ children }: { children: string | null })
{
  return children === null ? null : <p role="alert" className="error">{children}</p>;
}
