-- G150: two processes drive one element of an unresolved signal; GHDL 6.0.0 rejects it when it elaborates,
-- before the run (irq(1) is driven by setter and clearer), even though clearer has not assigned yet.
entity several_sources is
end entity several_sources;

architecture sim of several_sources is
  signal irq : bit_vector(1 downto 0);
  signal go  : bit := '0';
begin
  setter : process
  begin
    irq <= "11";
    wait;
  end process setter;

  clearer : process (go)
  begin
    if go = '1' then
      irq(1) <= '0';
    end if;
  end process clearer;
end architecture sim;
