$(document).ready(function () {

    function enableMultiSelect(page, select) {
        var multiselectOptions = {
            buttonClass: 'form-select form-select-sm input-inline',
            includeSelectAllOption: true,
            includeSelectAllIfMoreThan: 0,
            selectAllText: page.data('bank-filter-select-all-text'),
            selectAllNumber: false,
            nonSelectedText: page.data('bank-filter-non-selected-text'),
            nSelectedText: page.data('bank-filter-selected-text'),
            allSelectedText: page.data('bank-filter-all-selected-text'),
            disableIfEmpty: true,
            selectAllValue: page.data('select-all-value'),
            buttonTextAlignment: 'left',

            buttonText: function (options, select) {
                var totalOptions = $('option', select).length;

                if (options.length === 0)
                    return multiselectOptions.nonSelectedText;

                if (options.length === totalOptions)
                    return multiselectOptions.allSelectedText;

                if (options.length > 1)
                    return options.length + ' ' + multiselectOptions.nSelectedText;

                return $(options[0]).text();
            }
        };

        select.multiselect(multiselectOptions);
        select.multiselect('selectAll', false);
        select.next('div.btn-group').children('div.multiselect-container').eq(0).children('button.multiselect-all').eq(0).after($('<div class="dropdown-divider"></div>'));
        applyMultiSelectWidth(select);

        return multiselectOptions;
    }

    var page = $('.js-entity-manager');
    var tableElement = page.find('.js-entity-table');
    var stateFilter = $('.js-account-state-filter');
    var savingsFilter = $('.js-account-savings-filter');
    var bankFilter = $('.js-account-bank-filter');
    var bankMultiselectOptions = enableMultiSelect(page, bankFilter);

    var table = EntityManager.initialize({
        defaultSorting: [[1, 'desc'], [2, 'asc']],
        ajaxData: function (data) {
            var selectedBanks = bankFilter.val() ?? [];
            var totalBanks = bankFilter.find('option').length;

            data.isClosed = stateFilter.val();
            data.isSavingsAccount = savingsFilter.val();
            data.banksIds = selectedBanks.length === totalBanks && totalBanks > 0
                ? bankMultiselectOptions.selectAllValue
                : selectedBanks.join(page.data('separator-char'));
        },
        columns: [
            {
                "name": "Responsive",
                "className": "dtr-control align-middle",
                "searchable": false,
                "orderable": false
            },
            {
                "name": "Active",
                "className": "align-middle text-center",
                "render": function (data) {
                    if (data == '1')
                        return '<i class="fa-solid fa-check"></i>';
                    return '';
                }
            },
            { "name": "Name", "className": "align-middle text-start" },
            {
                "name": "IsSavingsAccount",
                "className": "align-middle text-center",
                "searchable": false,
                "render": function (data, type) {
                    if (type !== 'display') return data;
                    if (data !== '1') return '';
                    const label = page.data('savings-label');
                    return $('<i class="fa-solid fa-piggy-bank" role="img"></i>')
                        .attr({ title: label, 'aria-label': label })[0].outerHTML;
                }
            },
            { "name": "Bank", "className": "align-middle text-start" },
            { "name": "Iban", "className": "align-middle text-start" },
            { "name": "Bic", "className": "align-middle text-center" },
            {
                "name": "Buttons",
                "className": "align-middle text-end text-nowrap",
                "searchable": false,
                "orderable": false,
                "width": "0",
                "render": function (data) {
                    if (data == '' || data == null || !data.includes('¤'))
                        return "";

                    var dataArray = data.split('¤');

                    var btns = '';
                    if (dataArray[1] == '0') {
                        btns += '<button type="button" title="' + page.data('edit-action') + '" class="btn btn-secondary btn-sm js-entity-edit" style="margin-right:5px;" data-id="' + dataArray[0] + '"><i class="fa-solid fa-pen-to-square"></i></button>';
                        btns += '<button type="button" title="' + page.data('close-action') + '" class="btn btn-warning btn-sm js-entity-close" style="margin-right:5px;" data-id="' + dataArray[0] + '"><i class="fa-solid fa-square-xmark"></i></button>';
                    }
                    btns += '<button type="button" title="' + page.data('delete-action') + '" class="btn btn-danger btn-sm js-entity-delete" data-id="' + dataArray[0] + '"><i class="fa-solid fa-trash-can"></i></button>';
                    return btns;
                }
            }
        ],
        columnDefs: [
            // responsivePriority : Plus le chiffre est petit, plus la colonne est prioritaire (elle disparait le plus tard)
            { "responsivePriority": 0, "targets": 0 },  // Responsive
            { "responsivePriority": 0, "targets": 1 },  // Active
            { "responsivePriority": 0, "targets": 2 },  // Name
            { "responsivePriority": 1, "targets": 3 },  // Savings
            { "responsivePriority": 1, "targets": 4 },  // Bank
            { "responsivePriority": 2, "targets": 5 },  // Iban
            { "responsivePriority": 3, "targets": 6 },  // Bic
            { "responsivePriority": 0, "targets": 7 },  // Buttons
        ]
    });

    tableElement.on('click', '.js-entity-close', function (e) {
        e.preventDefault();

        var id = $(this).data('id');

        table.showConfirmation(
            page.data('close-url') + '?id=' + encodeURIComponent(id),
            page.data('close-title'),
            page.data('close-confirmation'),
            page.data('closed')
        );
    });

    stateFilter.add(savingsFilter).on('change', function () {
        table.draw();
    });

    bankFilter.on('change', function () {
        table.draw();
    });
});
