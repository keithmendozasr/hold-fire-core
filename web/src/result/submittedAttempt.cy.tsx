import {
  forgetSubmittedAttempt,
  postponeSubmittedAttempt,
  readSubmittedAttempt,
  rememberSubmittedAttempt,
} from './submittedAttempt.ts';

describe('submittedAttempt', () =>
{
  const first = { attemptId: 'attempt-1', submittedAt: 1 };
  const second = { attemptId: 'attempt-2', submittedAt: 2 };

  beforeEach(() =>
  {
    localStorage.clear();
    rememberSubmittedAttempt(first);
    rememberSubmittedAttempt(second);
  });

  it('comes back to an earlier attempt once the latest is forgotten', () =>
  {
    expect(readSubmittedAttempt()).to.deep.equal(second);

    forgetSubmittedAttempt('attempt-2');

    expect(readSubmittedAttempt()).to.deep.equal(first);
  });

  it('puts a postponed attempt behind the others', () =>
  {
    postponeSubmittedAttempt('attempt-2');

    expect(readSubmittedAttempt()).to.deep.equal(first);
  });
});
