entity enumr is end entity;
architecture a of enumr is
  type color is (r, g, b, w);
  subtype rgb is color range r to b;
  signal c : rgb := r;
begin
  process begin
    wait for 1 ns;
    c <= w;
    wait for 1 ns;
    report "after";
    wait;
  end process;
end architecture;
