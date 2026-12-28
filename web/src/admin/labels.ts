import type { AccountRole } from '../api/accounts.ts';
import type { AdminAccount } from '../api/admin.ts';

export const roleLabels: Record<AccountRole, string> = {
  Trainee: 'Trainee',
  Admin: 'Admin',
  SuperAdmin: 'Super-admin',
};

export function statusLabel(account: AdminAccount)
{
  if (account.status === 'Disabled')
  {
    return 'Disabled';
  }

  return account.isSetUp ? 'Active' : 'Invited';
}
