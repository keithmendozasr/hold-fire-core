import type { NoDecisionReason } from '../api/client.ts';

// Wording, codes and order from PRD 0004 4.2.
export const noDecisionLabels: Record<NoDecisionReason, string> = {
  SceneReading: 'I couldn\'t tell what was happening in the scene.',
  CueInterpretation: 'I saw what was happening but wasn\'t sure if it was a threat.',
  Hesitation: 'I knew what to do but couldn\'t commit.',
  FearOfError: 'I was afraid of making the wrong call.',
  Pace: 'I ran out of time while still thinking it through.',
  Distraction: 'I got distracted or missed the start.',
  Other: 'Other',
};
