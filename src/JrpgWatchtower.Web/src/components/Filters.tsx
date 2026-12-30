import { useId } from 'react';
import { enumLabel } from '../lib/format.ts';

interface FilterSelectProps {
  label: string;
  value: string | undefined;
  options: readonly string[];
  optionLabel?: (option: string) => string;
  onChange: (value: string) => void;
}

export function FilterSelect({ label, value, options, optionLabel = enumLabel, onChange }: FilterSelectProps) {
  const id = useId();
  return (
    <div className="filter">
      <label htmlFor={id}>{label}</label>
      <select id={id} value={value ?? ''} onChange={(event) => onChange(event.target.value)}>
        <option value="">All</option>
        {options.map((option) => (
          <option key={option} value={option}>
            {optionLabel(option)}
          </option>
        ))}
      </select>
    </div>
  );
}

interface FilterCheckboxProps {
  label: string;
  checked: boolean;
  onChange: (checked: boolean) => void;
}

export function FilterCheckbox({ label, checked, onChange }: FilterCheckboxProps) {
  return (
    <label className="filter-check">
      <input type="checkbox" checked={checked} onChange={(event) => onChange(event.target.checked)} />
      {label}
    </label>
  );
}

interface SearchBoxProps {
  label: string;
  value: string;
  onChange: (value: string) => void;
  onSearch: () => void;
}

export function SearchBox({ label, value, onChange, onSearch }: SearchBoxProps) {
  const id = useId();
  return (
    <form
      role="search"
      className="filter filter-search"
      onSubmit={(event) => {
        event.preventDefault();
        onSearch();
      }}
    >
      <label htmlFor={id}>{label}</label>
      <div className="input-row">
        <input
          id={id}
          type="search"
          maxLength={200}
          value={value}
          onChange={(event) => onChange(event.target.value)}
        />
        <button type="submit" className="button">
          Search
        </button>
      </div>
    </form>
  );
}
