import { useState } from 'react';
import { Check, Copy } from 'lucide-react';
import { truncateHash } from '../../utils/formatters';

interface CopyableMonoProps {
  value: string;
  truncate?: boolean;
  className?: string;
}

export function CopyableMono({ value, truncate = false, className = '' }: CopyableMonoProps) {
  const [copied, setCopied] = useState(false);

  const displayValue = truncate ? truncateHash(value) : value;

  const handleCopy = async () => {
    try {
      await navigator.clipboard.writeText(value);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1500);
    } catch {
      // Clipboard API unavailable in restricted contexts
    }
  };

  return (
    <span className={`inline-flex items-center gap-1.5 font-mono text-xs text-zinc-700 ${className}`}>
      <span title={value}>{displayValue}</span>
      <button
        type="button"
        onClick={handleCopy}
        title={`Copy ${value}`}
        aria-label={`Copy ${value}`}
        className="text-zinc-400 hover:text-zinc-900 transition-colors p-0.5 rounded focus:outline-none focus:ring-1 focus:ring-zinc-400"
      >
        {copied ? (
          <Check className="w-3.5 h-3.5 text-emerald-600" strokeWidth={1.75} />
        ) : (
          <Copy className="w-3.5 h-3.5" strokeWidth={1.5} />
        )}
      </button>
    </span>
  );
}
