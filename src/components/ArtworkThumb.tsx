import React, { useState } from 'react';
import { Disc3 } from 'lucide-react';

interface ArtworkThumbProps {
  src?: string | null;
  alt: string;
  size?: 'sm' | 'md' | 'lg';
  className?: string;
}

const SIZE_CLASSES = {
  sm: 'w-8 h-8 rounded',
  md: 'w-14 h-14 rounded-md',
  lg: 'w-28 h-28 rounded-md',
};

export const ArtworkThumb: React.FC<ArtworkThumbProps> = ({
  src,
  alt,
  size = 'sm',
  className = '',
}) => {
  const [failed, setFailed] = useState(false);

  if (!src || failed) {
    return (
      <div
        aria-label={`Missing artwork for ${alt}`}
        className={`${SIZE_CLASSES[size]} ${className} shrink-0 flex items-center justify-center bg-neutral-200 dark:bg-[#1E2228] border border-neutral-300 dark:border-[#2C313A] text-neutral-400 dark:text-[#555E6B]`}
      >
        <Disc3 className={size === 'lg' ? 'w-9 h-9' : size === 'md' ? 'w-5 h-5' : 'w-4 h-4'} />
      </div>
    );
  }

  return (
    <img
      src={src}
      alt={alt}
      loading="lazy"
      referrerPolicy="no-referrer"
      onError={() => setFailed(true)}
      className={`${SIZE_CLASSES[size]} ${className} shrink-0 object-cover border border-neutral-300/80 dark:border-[#2C313A] bg-[#1A1D22]`}
    />
  );
};
