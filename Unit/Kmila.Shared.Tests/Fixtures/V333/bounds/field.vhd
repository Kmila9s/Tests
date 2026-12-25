entity field is end entity;
architecture a of field is
  type rec is record d : natural range 0 to 7; end record;
begin
  process
    variable v : rec := (d => 0);
  begin
    wait for 1 ns;
    v.d := 8;
    report "after " & integer'image(v.d);
    wait;
  end process;
end architecture;
