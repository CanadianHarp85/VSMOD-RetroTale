# RetroTale development decisions

## 0.4.0

- Carry forward 0.3.2 as the verified replacement for 0.3.1.
- Use Manifold persistent dimensions for links that must survive restarts or empty periods. The local 0.6.1 probe verified server-side execution of `/manifold purge` with `controlserver` privilege. Limit automatic purging to a recorded instance owned by RetroTale after the link closes and visitor returns are safe.
- Use the paired destination-side Dynamic Transplanar in place of the old return pad for new links. Only the originating deck holds and consumes focus and Matera.
