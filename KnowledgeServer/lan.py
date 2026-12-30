"""Provision the optional, private LAN connection profile for the server and Unity builds."""
import base64
import asyncio
from contextlib import asynccontextmanager, nullcontext
import ipaddress
import json
from pathlib import Path
import secrets
import socket
import ssl

DIRECTORY = Path(__file__).resolve().parents[1] / 'KnowledgeData' / 'lan'
PROFILE = DIRECTORY / 'client.json'
CERT = DIRECTORY / 'server.pem'
KEY = DIRECTORY / 'server-key.pem'
PORT = 18643


def interface(value):
    addr = ipaddress.IPv4Interface(value)
    # Restrict the listener to RFC 1918 unicast addresses, excluding loopback and link-local.
    first, second = addr.ip.packed[:2]
    private = first == 10 or (first == 172 and 16 <= second <= 31) or (first, second) == (192, 168)
    if (not private or not 16 <= addr.network.prefixlen <= 30
            or addr.ip in (addr.network.network_address, addr.network.broadcast_address)):
        raise ValueError('请填写局域网主机 IPv4 和掩码长度，例如 10.0.0.20/24')
    return addr


def settings():
    if not PROFILE.is_file():
        return None
    config = json.loads(PROFILE.read_text('utf8'))
    addr = interface(config['interface'])
    pin = base64.b64encode(ssl.PEM_cert_to_DER_cert(CERT.read_text('ascii'))).decode('ascii')
    if (pin != config['certificate'] or config['url'] != f'https://{addr.ip}:{PORT}'
            or len(config['access']) < 32):
        raise ValueError('局域网连接配置与证书不匹配')
    return addr, config['access']


@asynccontextmanager
async def serve(app, addr):
    """Share the main event loop and recognizer, but never mount the management app on LAN."""
    import uvicorn

    class Listener(uvicorn.Server):
        def capture_signals(self):
            return nullcontext()  # Only the management server handles Ctrl+C.

    config = uvicorn.Config(app, host=str(addr.ip), port=PORT, proxy_headers=False,
                            ssl_certfile=str(CERT), ssl_keyfile=str(KEY), access_log=False,
                            log_level='warning', lifespan='off', ws='none', limit_concurrency=32,
                            timeout_graceful_shutdown=5)
    listener = Listener(config)
    with socket.socket() as sock:
        try:
            sock.bind((str(addr.ip), PORT))
        except OSError as exc:
            print(f'局域网未启动，请检查网卡地址 {addr.ip} 和端口 {PORT}。{exc}', flush=True)
            yield None
            return
        task = asyncio.create_task(listener.serve(sockets=[sock]))
        try:
            while not listener.started:
                if task.done():
                    await task
                    raise RuntimeError('局域网服务未启动')
                await asyncio.sleep(.05)
            print(f'客户端 https://{addr.ip}:{PORT}  允许网段 {addr.network}', flush=True)
            yield f'https://{addr.ip}:{PORT}'
        finally:
            listener.should_exit = True
            await task


def provision(value, move=False):
    import datetime as dt
    from cryptography import x509
    from cryptography.hazmat.primitives import hashes, serialization
    from cryptography.hazmat.primitives.asymmetric import rsa
    from cryptography.x509.oid import NameOID, ExtendedKeyUsageOID

    addr = interface(value)
    if not move and (PROFILE.exists() or KEY.exists() or CERT.exists()):
        raise SystemExit('已有局域网配置。若要换地址，请停服后使用 --move 保留客户端配对。')
    with socket.socket() as check:
        check.bind((str(addr.ip), 0))
    DIRECTORY.mkdir(mode=0o700, parents=True, exist_ok=True)
    if move:
        current = settings()
        if not current or not KEY.is_file():
            raise SystemExit('缺少原局域网配置或私钥，无法保留配对。')
        access = current[1]
        key = serialization.load_pem_private_key(KEY.read_bytes(), password=None)
        old_cert = CERT.read_bytes()
        if x509.load_pem_x509_certificate(old_cert).public_key().public_numbers() != key.public_key().public_numbers():
            raise SystemExit('原证书与私钥不匹配，配置未修改。')
    else:
        key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
        access = secrets.token_urlsafe(32)
    name = x509.Name([x509.NameAttribute(NameOID.COMMON_NAME, str(addr.ip))])
    now = dt.datetime.now(dt.timezone.utc)
    cert = (x509.CertificateBuilder().subject_name(name).issuer_name(name)
            .public_key(key.public_key()).serial_number(x509.random_serial_number())
            .not_valid_before(now - dt.timedelta(days=1)).not_valid_after(now + dt.timedelta(days=730))
            .add_extension(x509.SubjectAlternativeName([x509.IPAddress(addr.ip)]), False)
            .add_extension(x509.BasicConstraints(ca=False, path_length=None), True)
            .add_extension(x509.ExtendedKeyUsage([ExtendedKeyUsageOID.SERVER_AUTH]), False)
            .sign(key, hashes.SHA256()))
    if not move:
        KEY.touch(mode=0o600, exist_ok=False)
        KEY.write_bytes(key.private_bytes(serialization.Encoding.PEM, serialization.PrivateFormat.PKCS8,
                                          serialization.NoEncryption()))
    url = f'https://{addr.ip}:{PORT}'
    profile = dict(interface=str(addr), url=url, access=access,
                   certificate=base64.b64encode(cert.public_bytes(serialization.Encoding.DER)).decode('ascii'))
    from tempfile import TemporaryDirectory
    with TemporaryDirectory(dir=DIRECTORY) as temp:
        staged = Path(temp)
        (staged / PROFILE.name).write_text(json.dumps(profile), encoding='utf8')
        (staged / CERT.name).write_bytes(cert.public_bytes(serialization.Encoding.PEM))
        if move:
            (staged / 'old.pem').write_bytes(old_cert)
        (staged / CERT.name).replace(CERT)
        try:
            (staged / PROFILE.name).replace(PROFILE)
        except OSError:
            if move:
                (staged / 'old.pem').replace(CERT)
            raise
    print('已生成客户端连接配置', url, '允许子网', addr.network)


if __name__ == '__main__':
    import argparse
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('address', help='局域网地址及掩码长度')
    parser.add_argument('--move', action='store_true', help='保留原私钥和访问凭据，更换地址或续签证书')
    args = parser.parse_args()
    provision(args.address, args.move)
