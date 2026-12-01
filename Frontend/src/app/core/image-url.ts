/** Build the URL for an entity icon from its stored relative path (served under /images). */
export function imageUrl(path?: string | null): string {
  return path ? `/images/${path}` : '';
}
