import {
  type BatchStep,
  type PlannedValue,
  useTickStep,
} from '@/features/batches/api';
import { Checkbox } from '@/components/ui/checkbox';

type StepItemProps = {
  batchId: number;
  step: BatchStep;
};

function plannedText(planned: PlannedValue[]): string {
  return planned.map((p) => `${p.label} ${p.value} ${p.unit}`).join(' · ');
}

function doneTime(doneAt: string): string {
  return new Date(doneAt).toLocaleTimeString([], {
    hour: '2-digit',
    minute: '2-digit',
  });
}

export function StepItem({ batchId, step }: StepItemProps) {
  const tickStep = useTickStep(batchId);
  const checked = tickStep.isPending
    ? tickStep.variables.done
    : step.doneAt !== null;

  return (
    <li className={'flex flex-col gap-1'}>
      <label
        className={
          'flex min-h-11 items-center gap-3 rounded-lg border px-3 py-2'
        }
      >
        <Checkbox
          checked={checked}
          disabled={tickStep.isPending}
          onCheckedChange={(done) => tickStep.mutate({ stepId: step.id, done })}
        />
        <span className={'flex min-w-0 flex-1 flex-col'}>
          <span className={'font-medium'}>{step.title}</span>
          {step.planned.length > 0 && (
            <span className={'text-sm text-muted-foreground'}>
              {plannedText(step.planned)}
            </span>
          )}
        </span>
        {step.doneAt !== null && (
          <span className={'text-sm tabular-nums'}>
            {doneTime(step.doneAt)}
          </span>
        )}
      </label>
      {tickStep.isError && (
        <p role={'alert'} className={'text-sm text-destructive'}>
          {tickStep.error.message}
        </p>
      )}
    </li>
  );
}
