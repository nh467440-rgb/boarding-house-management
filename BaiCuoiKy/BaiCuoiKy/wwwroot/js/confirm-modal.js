(function () {
    function ensureModal() {
        var modal = document.getElementById('house88ConfirmModal');
        if (modal) return modal;

        modal = document.createElement('div');
        modal.id = 'house88ConfirmModal';
        modal.className = 'house88-confirm-overlay';
        modal.innerHTML = '' +
            '<div class="house88-confirm-box" role="dialog" aria-modal="true" aria-labelledby="house88ConfirmTitle">' +
            '  <div class="house88-confirm-head">' +
            '    <div class="house88-confirm-icon"><i class="fa-solid fa-circle-question"></i></div>' +
            '    <h3 class="house88-confirm-title" id="house88ConfirmTitle">Xác nhận thao tác</h3>' +
            '  </div>' +
            '  <p class="house88-confirm-message" id="house88ConfirmMessage"></p>' +
            '  <div class="house88-confirm-actions">' +
            '    <button type="button" class="house88-confirm-btn house88-confirm-cancel" id="house88ConfirmCancel">Hủy</button>' +
            '    <button type="button" class="house88-confirm-btn house88-confirm-ok" id="house88ConfirmOk">Xác nhận</button>' +
            '  </div>' +
            '</div>';
        document.body.appendChild(modal);
        return modal;
    }

    window.House88Confirm = {
        show: function (options) {
            options = options || {};
            var modal = ensureModal();
            var titleEl = modal.querySelector('#house88ConfirmTitle');
            var msgEl = modal.querySelector('#house88ConfirmMessage');
            var okBtn = modal.querySelector('#house88ConfirmOk');
            var cancelBtn = modal.querySelector('#house88ConfirmCancel');

            titleEl.textContent = options.title || 'Xác nhận thao tác';
            msgEl.textContent = options.message || 'Bạn có chắc chắn muốn thực hiện thao tác này không?';
            okBtn.textContent = options.okText || 'Xác nhận';
            cancelBtn.textContent = options.cancelText || 'Hủy';
            okBtn.classList.toggle('danger', options.type === 'danger');

            modal.classList.add('show');

            return new Promise(function (resolve) {
                function close(result) {
                    modal.classList.remove('show');
                    okBtn.removeEventListener('click', onOk);
                    cancelBtn.removeEventListener('click', onCancel);
                    modal.removeEventListener('click', onOverlay);
                    document.removeEventListener('keydown', onKey);
                    resolve(result);
                }
                function onOk() { close(true); }
                function onCancel() { close(false); }
                function onOverlay(e) { if (e.target === modal) close(false); }
                function onKey(e) { if (e.key === 'Escape') close(false); }

                okBtn.addEventListener('click', onOk);
                cancelBtn.addEventListener('click', onCancel);
                modal.addEventListener('click', onOverlay);
                document.addEventListener('keydown', onKey);
            });
        }
    };

    document.addEventListener('click', function (e) {
        var backBtn = e.target.closest('[data-house88-back]');
        if (backBtn) {
            e.preventDefault();
            var fallbackUrl = backBtn.getAttribute('data-fallback') || '/';
            var referrerPath = '';

            try {
                if (document.referrer) {
                    var referrerUrl = new URL(document.referrer);
                    if (referrerUrl.origin === location.origin) {
                        referrerPath = referrerUrl.pathname.toLowerCase();
                    }
                }
            } catch (err) {
                referrerPath = '';
            }

            var isAccountPage = referrerPath.indexOf('/account/login') >= 0 ||
                                referrerPath.indexOf('/account/register') >= 0 ||
                                referrerPath.indexOf('/account/forgotpassword') >= 0 ||
                                referrerPath.indexOf('/account/resetpassword') >= 0;

            if (document.referrer && document.referrer !== location.href && referrerPath && !isAccountPage) {
                history.back();
            } else {
                location.href = fallbackUrl;
            }
            return;
        }

        var el = e.target.closest('[data-confirm]');
        if (!el) return;

        var form = el.closest('form');
        var isSubmitButton = form && (el.tagName === 'BUTTON' || el.getAttribute('type') === 'submit');
        var isLink = el.tagName === 'A' && el.href;

        if (!isSubmitButton && !isLink && !el.hasAttribute('data-confirm-callback')) return;
        e.preventDefault();

        House88Confirm.show({
            title: el.getAttribute('data-confirm-title') || 'Xác nhận thao tác',
            message: el.getAttribute('data-confirm') || 'Bạn có chắc chắn muốn thực hiện thao tác này không?',
            okText: el.getAttribute('data-confirm-ok') || 'Xác nhận',
            cancelText: el.getAttribute('data-confirm-cancel') || 'Hủy',
            type: el.getAttribute('data-confirm-type') || ''
        }).then(function (ok) {
            if (!ok) return;

            if (el.hasAttribute('data-confirm-callback')) {
                var fn = window[el.getAttribute('data-confirm-callback')];
                if (typeof fn === 'function') fn(el);
                return;
            }

            if (isSubmitButton) {
                if (form.requestSubmit) {
                    var temp = document.createElement('button');
                    temp.type = 'submit';
                    temp.style.display = 'none';
                    form.appendChild(temp);
                    temp.click();
                    temp.remove();
                } else {
                    form.submit();
                }
                return;
            }

            if (isLink) location.href = el.href;
        });
    }, true);
})();
