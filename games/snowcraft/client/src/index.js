// Точка входа CDN-сборки. Подключение: <div data-snowcraft></div> + <script src=".../snowcraft.min.js"></script>
// или вручную: SnowCraft.mount(element, { sound: true, seed: null }).
import { SnowCraftLoader } from './index-core.js';

export { version, mount, mountAll, SnowCraftLoader } from './index-core.js';

SnowCraftLoader.autoStart();
