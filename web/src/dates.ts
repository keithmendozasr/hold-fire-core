const dateFormat = new Intl.DateTimeFormat('en-US', { dateStyle: 'medium' });

const dateTimeFormat = new Intl.DateTimeFormat('en-US', { dateStyle: 'medium', timeStyle: 'short' });

export const formatDate = (isoTime: string) => dateFormat.format(new Date(isoTime));

export const formatDateTime = (isoTime: string) => dateTimeFormat.format(new Date(isoTime));
