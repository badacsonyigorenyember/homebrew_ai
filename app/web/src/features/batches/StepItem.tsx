import {
  type BatchStep,
  type PlannedValue,
  useTickStep,
} from '@/features/batches/api';
import { Checkbox } from '@/components/ui/checkbox';
import { useState } from 'react';
import { Badge } from '@/components/ui/badge';
import { StepEditor } from '@/features/batches/StepEditor';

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

function differsFromPlan(step: BatchStep): boolean {
  return step.planned.some(
    (p) => step.actual[p.key] !== undefined && step.actual[p.key] !== p.value,
  );
}

export function StepItem({ batchId, step }: StepItemProps) {
  const tickStep = useTickStep(batchId);
  const [expanded, setExpanded] = useState(false);

  const checked = tickStep.isPending
    ? tickStep.variables.done
    : step.doneAt !== null;

  return (
    <li className={'flex flex-col gap-1'}>
      <div className={'flex rounded-lg border'}>
        <label
          className={'flex min-h-11 w-11 shrink-0 items-center justify-center'}
        >
          <Checkbox
            checked={checked}
            disabled={tickStep.isPending}
            onCheckedChange={(done) =>
              tickStep.mutate({ stepId: step.id, done })
            }
          />
          <span className={'sr-only'}>{step.title}</span>
        </label>
        <button
          type={'button'}
          aria-expanded={expanded}
          onClick={() => setExpanded(!expanded)}
          className={
            'flex min-w-0 flex-1 items-center gap-3 py-2 pr-3 text-left'
          }
        >
          <span className={'flex min-w-0 flex-1 flex-col'}>
            <span className={'font-medium'}>{step.title}</span>
            {step.planned.length > 0 && (
              <span className={'text-sm text-muted-foreground'}>
                {plannedText(step.planned)}
              </span>
            )}
            {step.note !== null && (
              <span className={'text-sm wrap-break-word'}>{step.note}</span>
            )}
            {differsFromPlan(step) && (
              <Badge variant={'outline'}>differs from plan</Badge>
            )}
          </span>
          {step.doneAt !== null && (
            <span className={'text-sm tabular-nums'}>
              {doneTime(step.doneAt)}
            </span>
          )}
        </button>
      </div>
      {expanded && (
        <StepEditor
          batchId={batchId}
          step={step}
          onClose={() => setExpanded(false)}
        />
      )}
      {tickStep.isError && (
        <p role={'alert'} className={'text-sm text-destructive'}>
          {tickStep.error.message}
        </p>
      )}
    </li>
  );
}
