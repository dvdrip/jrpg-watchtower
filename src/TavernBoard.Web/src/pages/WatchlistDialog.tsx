import { useState } from 'react';
import { useSaveWatchlistEntry } from '../api/queries.ts';
import {
  PRIORITIES,
  TARGET_TYPES,
  type Priority,
  type TargetType,
  type WatchlistEntry,
} from '../api/types.ts';
import { Dialog } from '../components/Dialog.tsx';
import { DialogForm, Field } from '../components/Form.tsx';
import {
  MAX_TEXT_LENGTH,
  parseLines,
  toFormErrors,
  type FieldErrors,
  type FormErrors,
} from '../lib/formErrors.ts';

const FIELDS = [
  'targetType',
  'name',
  'description',
  'priority',
  'isActive',
  'aliases',
  'excludedTopics',
] as const;
type FieldName = (typeof FIELDS)[number];

const LINE_TOO_LONG = `Use at most ${MAX_TEXT_LENGTH} characters per line.`;
const isTooLong = (text: string) => text.length > MAX_TEXT_LENGTH;

interface WatchlistDialogProps {
  entry?: WatchlistEntry;
  onClose: () => void;
  onDone: (message: string) => void;
}

export function WatchlistDialog({ entry, onClose, onDone }: WatchlistDialogProps) {
  const save = useSaveWatchlistEntry();
  const [targetType, setTargetType] = useState<TargetType>('Game');
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [priority, setPriority] = useState<Priority>(entry?.priority ?? 'Medium');
  const [isActive, setIsActive] = useState(entry?.isActive ?? true);
  const [aliases, setAliases] = useState(entry?.aliases.join('\n') ?? '');
  const [excludedTopics, setExcludedTopics] = useState(entry?.excludedTopics.join('\n') ?? '');
  const [errors, setErrors] = useState<FormErrors<FieldName>>({ fields: {}, form: [] });

  function submit() {
    const trimmedName = name.trim();
    const shared = {
      priority,
      aliases: parseLines(aliases),
      excludedTopics: parseLines(excludedTopics),
    };

    const fields: FieldErrors<FieldName> = {};
    if (!entry && !trimmedName) fields.name = 'Enter a name.';
    if (isTooLong(trimmedName)) fields.name = `Use at most ${MAX_TEXT_LENGTH} characters.`;
    if (shared.aliases.some(isTooLong)) fields.aliases = LINE_TOO_LONG;
    if (shared.excludedTopics.some(isTooLong)) fields.excludedTopics = LINE_TOO_LONG;
    setErrors({ fields, form: [] });
    if (Object.keys(fields).length > 0) return;

    save.mutate(
      entry
        ? { id: entry.id, body: { ...shared, isActive } }
        : {
            body: { ...shared, targetType, name: trimmedName, description: description.trim() || undefined },
          },
      {
        onSuccess: () => onDone(entry ? `${entry.name} updated.` : `${trimmedName} added.`),
        onError: (error) => setErrors(toFormErrors(error, FIELDS)),
      },
    );
  }

  return (
    <Dialog title={entry ? `Edit ${entry.name}` : 'Add entry'} busy={save.isPending} onClose={onClose}>
      <DialogForm
        errors={errors}
        saving={save.isPending}
        submitLabel="Save"
        onSubmit={submit}
        onCancel={onClose}
      >
        {!entry && (
          <>
            <Field label="Type" error={errors.fields.targetType}>
              {(control) => (
                <select
                  {...control}
                  value={targetType}
                  onChange={(event) => setTargetType(event.target.value as TargetType)}
                >
                  {TARGET_TYPES.map((type) => (
                    <option key={type}>{type}</option>
                  ))}
                </select>
              )}
            </Field>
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
            <Field
              label="Description (optional)"
              hint="Cannot be changed later."
              error={errors.fields.description}
            >
              {(control) => (
                <textarea
                  {...control}
                  rows={2}
                  value={description}
                  onChange={(event) => setDescription(event.target.value)}
                />
              )}
            </Field>
          </>
        )}
        <Field label="Priority" error={errors.fields.priority}>
          {(control) => (
            <select
              {...control}
              value={priority}
              onChange={(event) => setPriority(event.target.value as Priority)}
            >
              {PRIORITIES.map((level) => (
                <option key={level}>{level}</option>
              ))}
            </select>
          )}
        </Field>
        <Field label="Aliases (optional)" hint="One per line." error={errors.fields.aliases}>
          {(control) => (
            <textarea
              {...control}
              rows={3}
              value={aliases}
              onChange={(event) => setAliases(event.target.value)}
            />
          )}
        </Field>
        <Field label="Excluded topics (optional)" hint="One per line." error={errors.fields.excludedTopics}>
          {(control) => (
            <textarea
              {...control}
              rows={3}
              value={excludedTopics}
              onChange={(event) => setExcludedTopics(event.target.value)}
            />
          )}
        </Field>
        {entry && (
          <Field label="Active" error={errors.fields.isActive}>
            {(control) => (
              <input
                {...control}
                type="checkbox"
                checked={isActive}
                onChange={(event) => setIsActive(event.target.checked)}
              />
            )}
          </Field>
        )}
      </DialogForm>
    </Dialog>
  );
}
