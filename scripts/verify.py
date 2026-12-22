from pathlib import Path
from zipfile import ZipFile
import struct

for name, arch in [('win-x64',0x8664), ('win-arm64',0xaa64), ('osx-x64',0x01000007), ('osx-arm64',0x0100000c)]:
    with ZipFile(Path('dist/v1.2.1') / f'EnvDesk-1.2.1-{name}.zip') as z:
        assert z.testzip() is None
        assert z.read('README.md') == Path('README.md').read_bytes()
        assert z.read('LICENSE') == Path('LICENSE').read_bytes()
        if name.startswith('win'):
            exe = z.read('EnvDesk.exe')
            assert exe[:2]==b'MZ'
            pe, = struct.unpack_from('<I',exe,0x3c)
            assert exe[pe:pe+4]==b'PE\0\0'
            assert struct.unpack_from('<H',exe,pe+4)[0]==arch
            assert struct.unpack_from('<H',exe,pe+24+68)[0]==2
            for dll in [b'EnvDesk.dll',b'libSkiaSharp.dll',b'libHarfBuzzSharp.dll',b'Avalonia.Win32.dll']:
                assert dll in exe, dll
        else:
            exe = z.read('EnvDesk.app/Contents/MacOS/EnvDesk')
            assert struct.unpack_from('<II',exe)==(0xfeedfacf,arch)
        print(f'PASS {name} package contents, architecture and ZIP integrity')
