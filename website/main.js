import { dotnet } from './_framework/dotnet.js';

const canvas = document.getElementById('canvas');

const { setModuleImports, getAssemblyExports, getConfig } = await dotnet
    .withDiagnosticTracing(false)
    .withModuleConfig({
        canvas: canvas,
        print: (text) => console.log(text),
        printErr: (text) => console.error(text)
    })
    .create();

const config = getConfig();
const exports = await getAssemblyExports(config.mainAssemblyName);

setModuleImports('main.js', {
    saveWorldBase64: (b64) => {
        try {
            localStorage.setItem('voxel_world_dat', b64);
        } catch (e) {
            console.warn('Failed to save world to localStorage:', e);
        }
    },
    loadWorldBase64: () => {
        try {
            return localStorage.getItem('voxel_world_dat') || '';
        } catch {
            return '';
        }
    }
});

exports.VoxelEngine.Program.InitGame();

canvas.addEventListener('click', () => {
    if (!document.pointerLockElement && !exports.VoxelEngine.Program.IsGuiOpen()) {
        canvas.requestPointerLock();
    }
});

window.addEventListener('beforeunload', () => {
    exports.VoxelEngine.Program.SaveGame();
});

function frameLoop() {
    exports.VoxelEngine.Program.UpdateFrame();
    requestAnimationFrame(frameLoop);
}
requestAnimationFrame(frameLoop);
