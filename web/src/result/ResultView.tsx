import { useState } from 'react';
import { useApi } from '../api/ApiContext.ts';
import type { AttemptResult } from '../api/client.ts';
import { decisionLabels } from '../run/decisionLabels.ts';
import ScreenHeading from './ScreenHeading.tsx';

function headingFor({ gradingStatus, decision }: AttemptResult)
{
  if (gradingStatus === 'NotGraded')
  {
    return 'Not graded';
  }

  return decision === null ? 'No call made' : 'Your result';
}

function notGradedMessage({ decision, canRetryGrading }: AttemptResult)
{
  const saved = decision === null
    ? 'Your attempt is saved, but we could not prepare your feedback.'
    : 'Your answer is saved, but it could not be graded.';

  return canRetryGrading
    ? `${saved} You can try again without redoing the scenario.`
    : `${saved} You have used today's grading retries. Open Hold Fire again tomorrow in this browser to try once more.`;
}

type ResultViewProps = {
  result: AttemptResult;
  onRetry: () => void;
  onExit: () => void;
};

export default function ResultView({ result, onRetry, onExit }: ResultViewProps)
{
  const api = useApi();
  const [imageFailed, setImageFailed] = useState(false);
  const { gradingStatus, decision, score, feedback, questions, imageUrl } = result;
  const canRetry = gradingStatus === 'NotGraded' && result.canRetryGrading;

  return (
    <section className="result">
      <ScreenHeading>{headingFor(result)}</ScreenHeading>
      {decision !== null && <p>You chose <strong>{decisionLabels[decision]}</strong>.</p>}
      {decision === null && <p>You did not make a call in time, so this attempt has no score.</p>}
      {decision !== null && score !== null && (
        <p className="score"><strong>{score}</strong> out of 5</p>
      )}
      {gradingStatus === 'NotGraded' && <p>{notGradedMessage(result)}</p>}
      {feedback !== null && (
        <>
          <h2>Feedback</h2>
          <p className="feedback">{feedback}</p>
        </>
      )}
      {questions !== null && (
        <>
          <h2>Questions to think about</h2>
          <ul>
            {questions.map((question, index) => <li key={index}>{question}</li>)}
          </ul>
        </>
      )}
      <h2>The scene</h2>
      {imageFailed
        ? <p className="muted">The image could not be loaded.</p>
        : <img src={api.imageSrc(imageUrl)} alt="The scenario scene, shown again for review" onError={() => setImageFailed(true)} />}
      <div className="actions">
        {canRetry && <button type="button" className="button primary" onClick={onRetry}>Try grading again</button>}
        <button type="button" className={canRetry ? 'button' : 'button primary'} onClick={onExit}>Back to the library</button>
      </div>
    </section>
  );
}
