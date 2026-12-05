import type { BatchStep } from '@/features/batches/api';
import { StepItem } from '@/features/batches/StepItem';

type BrewDayChecklistProps = {
  batchId: number;
  steps: BatchStep[];
};

export function BrewDayChecklist({ batchId, steps }: BrewDayChecklistProps) {
  const doneCount = steps.filter((s) => s.doneAt !== null).length;

  return (
    <section className={'flex min-w-0 flex-col gap-3 lg:col-span-2'}>
      <h2 className={'text-lg font-semibold'}>
        Brew day · {doneCount}/{steps.length}
      </h2>
      <ul className={'flex flex-col gap-2'}>
        {steps.map((step) => (
          <StepItem key={step.id} batchId={batchId} step={step} />
        ))}
      </ul>
    </section>
  );
}
