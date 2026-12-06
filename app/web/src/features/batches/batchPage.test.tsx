import type { BatchDetail, BatchStep } from '@/features/batches/api';
import { describe, expect, it } from 'vitest';
import { server } from '@/test/server';
import { http, HttpResponse } from 'msw/http';
import { renderApp } from '@/test/renderApp';
import { userEvent } from '@testing-library/user-event';
import { screen } from '@testing-library/react';

const mashIn: BatchStep = {
  id: 101,
  position: 0,
  title: 'Mash in',
  planned: [{ key: 'grist_kg', label: 'Grist', value: 3.7, unit: 'kg' }],
  actual: {},
  note: null,
  doneAt: null,
};

const boil: BatchStep = {
  id: 102,
  position: 1,
  title: 'Boil',
  planned: [{ key: 'boil_min', label: 'Boil time', value: 60, unit: 'min' }],
  actual: {},
  note: null,
  doneAt: null,
};

const batch: BatchDetail = {
  id: 7,
  number: 1,
  name: 'Session IPA',
  styleCode: '21A',
  styleName: 'American IPA',
  brewDate: '2026-12-05',
  status: 'plan',
  og: 1.0402,
  measuredOG: null,
  fg: 1.008,
  abv: 4.1,
  ibu: 38.3,
  srm: 5.6,
  items: { fermentables: [], hops: [], yeast: [], extras: [] },
  steps: [mashIn, boil],
};

describe('batch page', () => {
  it('ticks a step: shows its time and moves the count', async () => {
    let steps = [mashIn, boil];
    let sent: unknown;

    server.use(
      http.get('/api/batches/7', () => HttpResponse.json({ ...batch, steps })),
      http.patch('/api/batches/7/steps/101', async ({ request }) => {
        sent = await request.json();
        const ticked = { ...mashIn, doneAt: '2026-12-05T13:56:00Z' };
        steps = [ticked, boil];

        return HttpResponse.json(ticked);
      }),
    );

    renderApp('/batches/7');

    const user = userEvent.setup();
    await user.click(await screen.findByRole('checkbox', { name: /^Mash in/ }));

    expect(
      await screen.findByRole('heading', { name: 'Brew day · 1/2' }),
    ).toBeInTheDocument();
    expect(screen.getByRole('checkbox', { name: /^Mash in/ })).toBeChecked();
    expect(screen.getByText(/^\d{2}:\d{2}/)).toBeInTheDocument();
    expect(sent).toEqual({ done: true });
  });

  it('shows a message and unticks the box when saving fails', async () => {
    server.use(
      http.get('/api/batches/7', () => HttpResponse.json(batch)),
      http.patch('/api/batches/7/steps/101', () =>
        HttpResponse.json(null, { status: 502 }),
      ),
    );

    renderApp('/batches/7');

    const user = userEvent.setup();
    await user.click(await screen.findByRole('checkbox', { name: /^Mash in/ }));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Saving the step failed: 502',
    );
    expect(
      screen.getByRole('checkbox', { name: /^Mash in/ }),
    ).not.toBeChecked();
    expect(
      await screen.findByRole('heading', { name: 'Brew day · 0/2' }),
    ).toBeInTheDocument();
  });

  it('shows "Batch not found" for an unknown batch', async () => {
    server.use(
      http.get('/api/batches/999', () =>
        HttpResponse.json({ title: 'Not found', status: 404 }, { status: 404 }),
      ),
    );

    renderApp('/batches/999');

    expect(
      await screen.findByRole('heading', { name: 'Batch not found' }),
    ).toBeInTheDocument();
  });

  it('saves a changed actual with Enter and marks the step', async () => {
    let steps = [mashIn, boil];
    let sent: unknown;

    server.use(
      http.get('/api/batches/7', () => HttpResponse.json({ ...batch, steps })),
      http.patch('/api/batches/7/steps/101', async ({ request }) => {
        sent = await request.json();
        const saved = { ...mashIn, actual: { grist_kg: 3.9 } };
        steps = [saved, boil];

        return HttpResponse.json(saved);
      }),
    );

    renderApp('/batches/7');

    const user = userEvent.setup();
    await user.click(await screen.findByRole('button', { name: /^Mash in/ }));
    const grist = screen.getByRole('spinbutton', { name: /^Grist/ });
    await user.clear(grist);
    await user.type(grist, '3.9{Enter}');

    expect(await screen.findByText('differs from plan')).toBeInTheDocument();
    expect(screen.queryByRole('spinbutton')).not.toBeInTheDocument();
    expect(sent).toEqual({ actual: { grist_kg: 3.9 }, note: '' });
  });

  it('saves a note and shows it', async () => {
    let steps = [mashIn, boil];
    let sent: unknown;

    server.use(
      http.get('/api/batches/7', () => HttpResponse.json({ ...batch, steps })),
      http.patch('/api/batches/7/steps/101', async ({ request }) => {
        sent = await request.json();
        const saved = {
          ...mashIn,
          actual: { grist_kg: mashIn.planned[0].value },
          note: 'Mash ph 5.3',
        };
        steps = [saved, boil];

        return HttpResponse.json(saved);
      }),
    );

    renderApp('/batches/7');
    const user = userEvent.setup();
    await user.click(await screen.findByRole('button', { name: /^Mash in/ }));
    await user.type(
      screen.getByRole('textbox', { name: 'Note' }),
      'Mash ph 5.3',
    );
    await user.click(await screen.findByRole('button', { name: 'Save' }));

    expect(await screen.findByText('Mash ph 5.3')).toBeInTheDocument();
    expect(sent).toEqual({
      actual: { grist_kg: mashIn.planned[0].value },
      note: 'Mash ph 5.3',
    });
  });

  it('cancels with Escape and keeps the old value', async () => {
    let sent = false;

    server.use(
      http.get('/api/batches/7', () => HttpResponse.json(batch)),
      http.patch('/api/batches/7/steps/101', async () => {
        sent = true;

        return HttpResponse.json(mashIn);
      }),
    );

    renderApp('/batches/7');
    const user = userEvent.setup();
    const mashInRow = await screen.findByRole('button', { name: /^Mash in/ });
    await user.click(mashInRow);
    const grist = screen.getByRole('spinbutton', { name: /^Grist/ });
    await user.clear(grist);
    await user.type(grist, '4.5');
    await user.keyboard('{Escape}');

    expect(screen.queryByRole('spinbutton')).not.toBeInTheDocument();

    await user.click(mashInRow);

    expect(screen.getByRole('spinbutton', { name: /^Grist/ })).toHaveValue(
      mashIn.planned[0].value,
    );
    expect(sent).toBe(false);
  });

  it('marks only the step whose actual differs from its plan', async () => {
    server.use(
      http.get('/api/batches/7', () =>
        HttpResponse.json({
          ...batch,
          steps: [
            { ...mashIn, actual: { grist_kg: mashIn.planned[0].value } },
            { ...boil, actual: { boil_min: 75 } },
          ],
        }),
      ),
    );

    renderApp('/batches/7');

    expect(await screen.findAllByText('differs from plan')).toHaveLength(1);
    expect(screen.getByRole('button', { name: /^Boil/ })).toHaveTextContent(
      'differs from plan',
    );
  });
});
