import type { ProblemDetails } from '../types/api';

interface ErrorBannerProps {
  message: string;
  problem?: ProblemDetails;
}

export function ErrorBanner({ message, problem }: ErrorBannerProps) {
  const fieldErrors = problem?.errors ? Object.entries(problem.errors) : [];

  return (
    <div className="alert alert-error" role="alert">
      <div>
        <strong>{problem?.title ?? 'Something went wrong'}</strong>
        {problem?.detail ? `: ${problem.detail}` : `: ${message}`}
      </div>
      {fieldErrors.length > 0 && (
        <ul>
          {fieldErrors.map(([field, messages]) => (
            <li key={field}>
              {field}: {messages.join(', ')}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
