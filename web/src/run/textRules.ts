// Mirrors AttemptTextLimits and AttemptTextRules in the API, which is authoritative: change both together.
export const reasoningMinLength = 20;
export const reasoningMaxLength = 2000;
export const otherTextMaxLength = 200;

/** Code points of the trimmed text, which is how the server and PostgreSQL count. */
export const textLength = (text: string) => [...text.trim()].length;
