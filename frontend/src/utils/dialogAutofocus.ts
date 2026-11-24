/**
 * Ref callback que deja el atributo HTML `autofocus` en un control de un <dialog>.
 *
 * `showModal()` enfoca el primer elemento con ese atributo. La prop `autoFocus` de React no sirve aquí: no
 * escribe el atributo, y su `focus()` se ejecuta al montar, cuando el diálogo todavía está cerrado.
 */
export const markAutofocus = (element: HTMLElement | null): void => {
  element?.setAttribute('autofocus', '');
};
