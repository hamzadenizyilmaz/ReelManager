import { config, type IconDefinition } from '@fortawesome/fontawesome-svg-core';
import '@fortawesome/fontawesome-svg-core/styles.css';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';

// The style sheet above is bundled, so the library must not add its own copy at run time.
config.autoAddCss = false;

export function Icon({ icon, label, className, color }: { icon: IconDefinition; label?: string; className?: string; color?: string }) {
  return <FontAwesomeIcon icon={icon} className={className} style={color ? { color } : undefined} {...(label ? { role: 'img', 'aria-label': label, 'aria-hidden': false } : {})} />;
}
