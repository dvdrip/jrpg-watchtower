import { useState } from 'react';
import { useSaveSource } from '../api/queries.ts';
import {
  RELIABILITY_LEVELS,
  SOURCE_TYPES,
  type NewsSource,
  type ReliabilityLevel,
  type SourceType,
} from '../api/types.ts';
import { Dialog } from '../components/Dialog.tsx';
import { DialogForm, Field } from '../components/Form.tsx';
import { enumLabel } from '../lib/format.ts';
import { toFormErrors, type FieldErrors, type FormErrors } from '../lib/formErrors.ts';
import { safeHttpUrl } from '../lib/safeUrl.ts';

const FIELDS = ['name', 'websiteUrl', 'feedUrl', 'sourceType', 'reliabilityLevel'] as const;
type FieldName = (typeof FIELDS)[number];

const BAD_URL = 'Enter a full http:// or https:// address.';

interface SourceDialogProps {
  source?: NewsSource;
  onClose: () => void;
  onDone: (message: string) => void;
}

export function SourceDialog({ source, onClose, onDone }: SourceDialogProps) {
  const save = useSaveSource();
  const [name, setName] = useState(source?.name ?? '');
  const [sourceType, setSourceType] = useState<SourceType>(source?.sourceType ?? 'Rss');
  const [websiteUrl, setWebsiteUrl] = useState(source?.websiteUrl ?? '');
  const [feedUrl, setFeedUrl] = useState(source?.feedUrl ?? '');
  const [reliabilityLevel, setReliabilityLevel] = useState<ReliabilityLevel>(
    source?.reliabilityLevel ?? 'Medium',
  );
  const [errors, setErrors] = useState<FormErrors<FieldName>>({ fields: {}, form: [] });

  function submit() {
    const body = {
      name: name.trim(),
      websiteUrl: websiteUrl.trim(),
      feedUrl: feedUrl.trim() || null,
      sourceType,
      reliabilityLevel,
    };

    const fields: FieldErrors<FieldName> = {};
    if (!body.name) fields.name = 'Enter a name.';
    if (!safeHttpUrl(body.websiteUrl)) fields.websiteUrl = BAD_URL;
    if (body.feedUrl === null) {
      if (sourceType === 'Rss') fields.feedUrl = 'RSS sources need a feed address.';
    } else if (!safeHttpUrl(body.feedUrl)) {
      fields.feedUrl = BAD_URL;
    }
    setErrors({ fields, form: [] });
    if (Object.keys(fields).length > 0) return;

    save.mutate(source ? { id: source.id, body: { ...body, isActive: source.isActive } } : { body }, {
      onSuccess: () => onDone(`${body.name} ${source ? 'updated' : 'added'}.`),
      onError: (error) => setErrors(toFormErrors(error, FIELDS)),
    });
  }

  return (
    <Dialog title={source ? `Edit ${source.name}` : 'Add source'} busy={save.isPending} onClose={onClose}>
      <DialogForm
        errors={errors}
        saving={save.isPending}
        submitLabel="Save"
        onSubmit={submit}
        onCancel={onClose}
      >
        <Field label="Name" error={errors.fields.name}>
          {(control) => (
            <input
              {...control}
              required
              autoComplete="off"
              value={name}
              onChange={(event) => setName(event.target.value)}
            />
          )}
        </Field>
        <Field label="Type" error={errors.fields.sourceType}>
          {(control) => (
            <select
              {...control}
              value={sourceType}
              onChange={(event) => setSourceType(event.target.value as SourceType)}
            >
              {SOURCE_TYPES.map((type) => (
                <option key={type} value={type}>
                  {enumLabel(type)}
                </option>
              ))}
            </select>
          )}
        </Field>
        <Field label="Website address" error={errors.fields.websiteUrl}>
          {(control) => (
            <input
              {...control}
              type="url"
              required
              autoComplete="off"
              value={websiteUrl}
              onChange={(event) => setWebsiteUrl(event.target.value)}
            />
          )}
        </Field>
        <Field
          label={sourceType === 'Rss' ? 'Feed address' : 'Feed address (optional)'}
          error={errors.fields.feedUrl}
        >
          {(control) => (
            <input
              {...control}
              type="url"
              required={sourceType === 'Rss'}
              autoComplete="off"
              value={feedUrl}
              onChange={(event) => setFeedUrl(event.target.value)}
            />
          )}
        </Field>
        <Field
          label="Reliability"
          hint="Affects verification. Use Official only for publishers and developers."
          error={errors.fields.reliabilityLevel}
        >
          {(control) => (
            <select
              {...control}
              value={reliabilityLevel}
              onChange={(event) => setReliabilityLevel(event.target.value as ReliabilityLevel)}
            >
              {RELIABILITY_LEVELS.map((level) => (
                <option key={level}>{level}</option>
              ))}
            </select>
          )}
        </Field>
      </DialogForm>
    </Dialog>
  );
}
