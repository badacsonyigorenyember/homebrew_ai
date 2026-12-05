import z from 'zod';
import { type BatchStep, useSaveStep } from '@/features/batches/api';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import type { KeyboardEvent } from 'react';
import { FieldGroup } from '@/components/ui/field';
import { Field, FieldLabel, FieldError } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Button } from '@/components/ui/button';

const stepSchema = z.object({
  actual: z.array(z.number('Enter a number')),
  note: z.string(),
});

type StepValues = z.infer<typeof stepSchema>;

type StepEditorProps = {
  batchId: number;
  step: BatchStep;
  onClose: () => void;
};

export function StepEditor({ batchId, step, onClose }: StepEditorProps) {
  const saveStep = useSaveStep(batchId);

  const form = useForm<StepValues>({
    resolver: zodResolver(stepSchema),
    defaultValues: {
      actual: step.planned.map((p) => step.actual[p.key] ?? p.value),
      note: step.note ?? '',
    },
  });

  const errors = form.formState.errors;

  function onSubmit(values: StepValues) {
    const actual = Object.fromEntries(
      step.planned.map((p, index) => [p.key, values.actual[index]]),
    );

    saveStep.mutate(
      { stepId: step.id, actual, note: values.note },
      { onSuccess: onClose },
    );
  }

  function onKeyDown(event: KeyboardEvent<HTMLFormElement>) {
    if (event.key === 'Escape') {
      onClose();
    }
  }

  return (
    <form
      onSubmit={form.handleSubmit(onSubmit)}
      onKeyDown={onKeyDown}
      className={'rounded-lg border p-3'}
    >
      <FieldGroup>
        {step.planned.map((p, index) => (
          <Field key={p.key} data-invalid={!!errors.actual?.[index]}>
            <FieldLabel htmlFor={`step-${step.id}-${index}`}>
              {p.label} ({p.unit}) · planned {p.value}
            </FieldLabel>
            <Input
              id={`step-${step.id}-${index}`}
              type={'number'}
              step={'any'}
              inputMode={'decimal'}
              autoFocus={index === 0}
              aria-invalid={!!errors.actual?.[index]}
              {...form.register(`actual.${index}`, { valueAsNumber: true })}
            />
            <FieldError errors={[errors.actual?.[index]]} />
          </Field>
        ))}
        <Field>
          <FieldLabel htmlFor={`step-${step.id}-note`}>Note</FieldLabel>
          <Input
            id={`step-${step.id}-note`}
            autoFocus={step.planned.length === 0}
            {...form.register('note')}
          />
          <Field>
            {saveStep.isError && (
              <p role={'alert'} className={'text-sm text-destructive'}>
                {saveStep.error.message}
              </p>
            )}
            <div className={'flex gap-2'}>
              <Button type={'submit'} disabled={saveStep.isPending}>
                Save
              </Button>
              <Button type={'button'} variant="outline" onClick={onClose}>
                Cancel
              </Button>
            </div>
          </Field>
        </Field>
      </FieldGroup>
    </form>
  );
}
